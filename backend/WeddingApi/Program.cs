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
var connection = ConnectionStringHelper.Normalize(config.GetConnectionString("Default") ?? config["DATABASE_URL"]);
builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(connection));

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
    .AddPolicy("Admin", p => p.RequireAuthenticatedUser().RequireRole("Admin"));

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
static string ClientKey(HttpContext c) => c.Connection.RemoteIpAddress?.ToString() ?? "unknown";
static RateLimitPartition<string> Fixed(string prefix, HttpContext c, int permits, TimeSpan window) =>
    RateLimitPartition.GetFixedWindowLimiter($"{prefix}:{ClientKey(c)}", _ => new FixedWindowRateLimiterOptions
    {
        PermitLimit = permits, Window = window, QueueLimit = 0
    });

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(c => Fixed("global", c, 240, TimeSpan.FromMinutes(1)));
    o.AddPolicy("login", c => Fixed("login", c, 5, TimeSpan.FromMinutes(1)));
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

// ---------- Inisialisasi database & seed ----------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (string.Equals(config["Database:Mode"], "Migrate", StringComparison.OrdinalIgnoreCase))
        await db.Database.MigrateAsync();
    else
        await db.Database.EnsureCreatedAsync();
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

// if (config.GetValue("Docs:Enabled", false))
// {
//     app.MapOpenApi();
//     app.MapScalarApiReference(); // UI dokumentasi di /scalar
// }
if (env.IsDevelopment() || config.GetValue("Docs:Enabled", false))
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}


app.Run();

public partial class Program;
