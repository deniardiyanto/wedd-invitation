using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using WeddingApi.Data;
using WeddingApi.Models;
using WeddingApi.Services;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;
var env = builder.Environment;

// Platform seperti Render/Railway/Heroku menyuntikkan PORT.
if (Environment.GetEnvironmentVariable("PORT") is { Length: > 0 } port)
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 12_000_000);
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 12_000_000);

// ---------- Database ----------
// Postgres (default, produksi). Sqlite hanya untuk uji coba lokal tanpa Docker dan untuk tes otomatis.
var useSqlite = string.Equals(config["Database:Provider"], "Sqlite", StringComparison.OrdinalIgnoreCase);
var connection = useSqlite
    ? config.GetConnectionString("Default") ?? "Data Source=wedding.db"
    : ConnectionStringHelper.Normalize(config.GetConnectionString("Default") ?? config["DATABASE_URL"]);

builder.Services.AddDbContext<AppDbContext>(o =>
{
    if (useSqlite) o.UseSqlite(connection);
    else o.UseNpgsql(connection);
});

// ---------- Konteks tenant, filter akses, audit ----------
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<TenantScope>();
builder.Services.AddScoped<TenantScopeFilter>();
builder.Services.AddScoped<InvitationScopeFilter>();
builder.Services.AddScoped<BypassScopeFilter>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<DesignService>();
builder.Services.AddScoped<PlanService>();

// ---------- Pembayaran ----------
// Penyedia asli didaftarkan di sini sebagai IPaymentProvider tambahan, lalu dipilih lewat Payments:Provider.
builder.Services.AddSingleton<MockPaymentProvider>();
builder.Services.AddSingleton<IPaymentProvider>(sp => sp.GetRequiredService<MockPaymentProvider>());
builder.Services.AddSingleton<PaymentGateway>();
builder.Services.AddScoped<PaymentProcessor>();

// ---------- Auth (JWT) ----------
builder.Services.Configure<JwtOptions>(config.GetSection("Jwt"));
var jwt = config.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (jwt.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key wajib diisi minimal 32 karakter (set lewat environment variable Jwt__Key).");
if (!env.IsDevelopment() && jwt.Key.StartsWith("DEV-ONLY", StringComparison.Ordinal))
    throw new InvalidOperationException("Jwt:Key masih memakai kunci contoh pengembangan. Ganti dengan kunci acak yang kuat.");

builder.Services.AddSingleton<TokenService>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = jwt.Issuer,
        ValidateAudience = true, ValidAudience = jwt.Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        RoleClaimType = "role",
        NameClaimType = "email"
    };
});
builder.Services.AddAuthorizationBuilder()
    // Customer: harus CustomerAdmin dan punya klaim tenant; keanggotaan diverifikasi ulang oleh TenantScopeFilter.
    .AddPolicy("Customer", p => p.RequireAuthenticatedUser().RequireRole(Roles.CustomerAdmin).RequireClaim("tid"))
    .AddPolicy("SuperAdmin", p => p.RequireAuthenticatedUser().RequireRole(Roles.SuperAdmin));

// ---------- Storage ----------
if (string.Equals(config["Storage:Provider"], "S3", StringComparison.OrdinalIgnoreCase))
    builder.Services.AddSingleton<IPhotoStorage, S3PhotoStorage>();
else
    builder.Services.AddSingleton<IPhotoStorage, LocalPhotoStorage>();

// ---------- CORS ----------
var origins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddPolicy("frontend", p =>
    p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

// ---------- Rate limiting (anti-spam / brute force) ----------
// RateLimiting:Enabled=false hanya untuk tes otomatis.
var rateLimitEnabled = config.GetValue("RateLimiting:Enabled", true);
RateLimitPartition<string> Fixed(string prefix, HttpContext c, int permits, TimeSpan window) =>
    rateLimitEnabled
        ? RateLimitPartition.GetFixedWindowLimiter($"{prefix}:{c.Connection.RemoteIpAddress}", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permits, Window = window, QueueLimit = 0
        })
        : RateLimitPartition.GetNoLimiter(prefix);

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(c => Fixed("global", c, 240, TimeSpan.FromMinutes(1)));
    o.AddPolicy("login", c => Fixed("login", c, 5, TimeSpan.FromMinutes(1)));
    o.AddPolicy("register", c => Fixed("register", c, 5, TimeSpan.FromMinutes(10)));
    o.AddPolicy("public-write", c => Fixed("write", c, 8, TimeSpan.FromMinutes(10)));
    o.AddPolicy("upload", c => Fixed("upload", c, 60, TimeSpan.FromMinutes(1)));
    o.OnRejected = async (ctx, ct) =>
    {
        ctx.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        if (ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry))
            ctx.HttpContext.Response.Headers.RetryAfter = ((int)retry.TotalSeconds).ToString();
        await ctx.HttpContext.Response.WriteAsJsonAsync(new { title = "Terlalu banyak permintaan. Coba lagi sebentar lagi." }, ct);
    };
});

builder.Services.AddControllers().AddJsonOptions(o =>
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Di belakang reverse proxy PaaS alamat proxy tidak diketahui; batasi lewat jaringan platform bila memungkinkan.
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();
_ = app.Services.GetRequiredService<PaymentGateway>(); // gagal cepat bila penyedia salah atau tiruan di produksi

// ---------- Inisialisasi database & seed ----------
using (var scopeHolder = app.Services.CreateScope())
{
    var sp = scopeHolder.ServiceProvider;
    var db = sp.GetRequiredService<AppDbContext>();
    var migrate = string.Equals(config["Database:Mode"], "Migrate", StringComparison.OrdinalIgnoreCase);

    if (migrate)
    {
        await db.Database.MigrateAsync();
    }
    else
    {
        // Skema lama (sebelum multi-tenant) tidak bisa di-upgrade otomatis oleh EnsureCreated.
        if (db.Database.IsNpgsql() &&
            await db.Database.SqlQueryRaw<bool>("SELECT to_regclass('public.admin_users') IS NOT NULL AS \"Value\"").SingleAsync())
        {
            throw new InvalidOperationException(
                "Database masih berisi skema lama (sebelum multi-tenant). Hapus database lalu jalankan ulang, " +
                "mis. untuk Docker lokal: 'docker compose down -v' lalu 'docker compose up -d'.");
        }
        // Skema Fase 1 (tanpa katalog template) juga tidak bisa di-upgrade otomatis oleh EnsureCreated.
        if (db.Database.IsNpgsql() &&
            await db.Database.SqlQueryRaw<bool>("SELECT to_regclass('public.invitations') IS NOT NULL AND to_regclass('public.templates') IS NULL AS \"Value\"").SingleAsync())
        {
            throw new InvalidOperationException(
                "Database masih berisi skema Fase 1 (tanpa katalog template). Hapus database lalu jalankan ulang, " +
                "mis. untuk Docker lokal: 'docker compose down -v' lalu 'docker compose up -d'.");
        }
        // Skema Fase 2 (tanpa paket/transaksi) juga tidak bisa di-upgrade otomatis.
        if (db.Database.IsNpgsql() &&
            await db.Database.SqlQueryRaw<bool>("SELECT to_regclass('public.invitations') IS NOT NULL AND to_regclass('public.plans') IS NULL AS \"Value\"").SingleAsync())
        {
            throw new InvalidOperationException(
                "Database masih berisi skema Fase 2 (tanpa paket dan transaksi). Hapus database lalu jalankan ulang, " +
                "mis. untuk Docker lokal: 'docker compose down -v' lalu 'docker compose up -d'.");
        }
        await db.Database.EnsureCreatedAsync();
    }

    // Seed berjalan di luar request: satu-satunya tempat (selain jalur publik/platform) yang memakai Bypass.
    sp.GetRequiredService<TenantScope>().Bypass = true;
    await SeedData.RunAsync(db, config, app.Logger);
}

// ---------- Pipeline ----------
app.UseForwardedHeaders();

if (env.IsDevelopment())
    app.UseDeveloperExceptionPage();
else
{
    app.UseHsts();
    app.UseExceptionHandler(a => a.Run(async c =>
    {
        c.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await c.Response.WriteAsJsonAsync(new { title = "Terjadi kesalahan pada server." });
    }));
}

app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["Referrer-Policy"] = "strict-origin-when-cross-origin";
    h["X-Frame-Options"] = "DENY";
    await next();
});

app.UseCors("frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (app.Services.GetRequiredService<IPhotoStorage>() is LocalPhotoStorage local)
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(local.Root),
        RequestPath = "/uploads",
        OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "public,max-age=31536000,immutable"
    });
}

app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).DisableRateLimiting();

if (config.GetValue("Docs:Enabled", false))
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // UI dokumentasi di /scalar
}

app.Run();

public partial class Program;
