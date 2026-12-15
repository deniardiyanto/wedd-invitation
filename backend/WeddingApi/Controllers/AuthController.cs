using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Dtos;
using WeddingApi.Services;

namespace WeddingApi.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AppDbContext db, TokenService tokens) : ControllerBase
{
    private const int WorkFactor = 11;
    // Hash tiruan agar waktu respons sama baik email ada maupun tidak (mengurangi user enumeration).
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("tidak-dipakai", WorkFactor);

    [HttpPost("login")]
    [EnableRateLimiting("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest req, CancellationToken ct)
    {
        var email = req.Email.Trim().ToLowerInvariant();
        var user = await db.AdminUsers.FirstOrDefaultAsync(u => u.Email == email, ct);
        var valid = BCrypt.Net.BCrypt.Verify(req.Password, user?.PasswordHash ?? DummyHash);

        if (user is null || !valid)
            return Unauthorized(new ProblemDetails { Title = "Email atau kata sandi salah." });

        var (token, expires) = tokens.Create(user);
        return new LoginResponse(token, expires, user.Email);
    }

    [HttpGet("me")]
    [Authorize(Policy = "Admin")]
    public ActionResult<object> Me() => new { email = User.FindFirstValue("email") };

    [HttpPost("change-password")]
    [Authorize(Policy = "Admin")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest req, CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirstValue("sub"), out var id)) return Unauthorized();
        var user = await db.AdminUsers.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return Unauthorized();

        if (!BCrypt.Net.BCrypt.Verify(req.CurrentPassword, user.PasswordHash))
        {
            ModelState.AddModelError(nameof(req.CurrentPassword), "Kata sandi saat ini salah.");
            return ValidationProblem(ModelState);
        }

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.NewPassword, WorkFactor);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
