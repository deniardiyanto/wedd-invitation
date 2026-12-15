using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using WeddingApi.Models;

namespace WeddingApi.Services;

public class JwtOptions
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "wedding-api";
    public string Audience { get; set; } = "wedding-admin";
    public int ExpiresMinutes { get; set; } = 120;
}

public class TokenService(IOptions<JwtOptions> options)
{
    private readonly JwtOptions _o = options.Value;

    /// <summary>Klaim: sub (id pengguna), email, role (SuperAdmin|CustomerAdmin), tid (tenant, hanya customer).</summary>
    public (string Token, DateTime ExpiresAt) Create(AppUser user, string role, int? tenantId)
    {
        var expires = DateTime.UtcNow.AddMinutes(_o.ExpiresMinutes);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_o.Key));

        var claims = new List<Claim>
        {
            new("sub", user.Id.ToString()),
            new("email", user.Email),
            new("role", role)
        };
        if (tenantId is int t) claims.Add(new Claim("tid", t.ToString()));

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _o.Issuer,
            Audience = _o.Audience,
            Expires = expires,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(claims)
        };
        return (new JsonWebTokenHandler().CreateToken(descriptor), expires);
    }
}
