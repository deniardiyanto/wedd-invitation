using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Dtos;
using WeddingApi.Models;
using WeddingApi.Services;

namespace WeddingApi.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AppDbContext db, TokenService tokens, AuditService audit, IConfiguration config)
    : ControllerBase
{
    private const int WorkFactor = 11;
    // Hash tiruan agar waktu respons sama baik email ada maupun tidak (mengurangi user enumeration).
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("tidak-dipakai", WorkFactor);

    private ObjectResult Fail(int status, string title) =>
        new(new ProblemDetails { Status = status, Title = title }) { StatusCode = status };

    /// <summary>Login Super Admin maupun Customer Admin. Peran dan tenant ditentukan server, bukan klien.</summary>
    [HttpPost("login")]
    [EnableRateLimiting("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest req, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        var valid = BCrypt.Net.BCrypt.Verify(req.Password, user?.PasswordHash ?? DummyHash);

        if (user is null || !valid)
            return Unauthorized(new ProblemDetails { Status = 401, Title = "Email atau kata sandi salah." });

        string role;
        int? tenantId = null;
        string? tenantName = null;

        if (user.IsSuperAdmin)
        {
            role = Roles.SuperAdmin;
        }
        else
        {
            var membership = await db.Memberships.AsNoTracking()
                .Where(m => m.UserId == user.Id).OrderBy(m => m.Id)
                .Select(m => new { m.TenantId, m.Tenant!.Name, m.Tenant.Status })
                .FirstOrDefaultAsync(ct);

            if (membership is null) return Fail(403, "Akun belum terhubung ke organisasi mana pun.");
            if (membership.Status != TenantStatus.Active) return Fail(403, "Akun organisasi ditangguhkan. Hubungi pengelola platform.");

            role = Roles.CustomerAdmin;
            tenantId = membership.TenantId;
            tenantName = membership.Name;
        }

        user.LastLoginAt = DateTime.UtcNow;
        audit.Log("auth.login", "User", user.Id, tenantId: tenantId, userId: user.Id);
        await db.SaveChangesAsync(ct);

        var (token, expires) = tokens.Create(user, role, tenantId);
        return new LoginResponse(token, expires, user.Email, role, tenantId, tenantName);
    }

    /// <summary>Pendaftaran customer baru: membuat organisasi (tenant) + akun pemilik.</summary>
    [HttpPost("register")]
    [EnableRateLimiting("register")]
    public async Task<ActionResult<LoginResponse>> Register([FromBody] RegisterRequest req, CancellationToken ct)
    {
        if (!config.GetValue("Registration:Enabled", true))
            return Fail(403, "Pendaftaran sedang ditutup.");

        var email = req.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
            return EmailTaken();

        var tenant = new Tenant { Name = req.TenantName.Trim() };
        var user = new AppUser { Email = email, PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password, WorkFactor), LastLoginAt = DateTime.UtcNow };
        db.Memberships.Add(new Membership { Tenant = tenant, User = user, Role = MembershipRoles.Owner });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return EmailTaken(); // balapan: email yang sama didaftarkan bersamaan (indeks unik)
        }

        audit.Log("auth.register", "Tenant", tenant.Id, tenant.Name, tenant.Id, user.Id);
        await db.SaveChangesAsync(ct);

        var (token, expires) = tokens.Create(user, Roles.CustomerAdmin, tenant.Id);
        return new LoginResponse(token, expires, user.Email, Roles.CustomerAdmin, tenant.Id, tenant.Name);
    }

    private ActionResult EmailTaken()
    {
        ModelState.AddModelError(nameof(RegisterRequest.Email), "Email sudah terdaftar.");
        return ValidationProblem(ModelState);
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<MeDto>> Me(CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue("sub"), out var userId)) return Unauthorized();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return Unauthorized();

        if (user.IsSuperAdmin) return new MeDto(user.Email, Roles.SuperAdmin, null, null);

        if (!int.TryParse(User.FindFirstValue("tid"), out var tenantId)) return Unauthorized();
        var tenant = await db.Memberships.AsNoTracking()
            .Where(m => m.UserId == userId && m.TenantId == tenantId)
            .Select(m => new { m.Tenant!.Name, m.Tenant.Status })
            .FirstOrDefaultAsync(ct);
        if (tenant is null || tenant.Status != TenantStatus.Active) return Unauthorized();

        return new MeDto(user.Email, Roles.CustomerAdmin, tenantId, tenant.Name);
    }

    [HttpPost("change-password")]
    [Authorize]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest req, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue("sub"), out var id)) return Unauthorized();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return Unauthorized();

        if (!BCrypt.Net.BCrypt.Verify(req.CurrentPassword, user.PasswordHash))
        {
            ModelState.AddModelError(nameof(req.CurrentPassword), "Kata sandi saat ini salah.");
            return ValidationProblem(ModelState);
        }

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.NewPassword, WorkFactor);
        audit.Log("auth.change_password", "User", user.Id);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
