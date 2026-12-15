using System.Security.Claims;
using WeddingApi.Data;
using WeddingApi.Models;

namespace WeddingApi.Services;

/// <summary>
/// Mencatat aktivitas penting. Log hanya ditambahkan ke DbContext; ikut tersimpan pada SaveChanges
/// berikutnya milik pemanggil, sehingga perubahan data dan catatannya atomik.
/// </summary>
public class AuditService(AppDbContext db, IHttpContextAccessor http)
{
    public void Log(string action, string? entityType = null, object? entityId = null, string? detail = null,
        int? tenantId = null, int? userId = null)
    {
        var ctx = http.HttpContext;
        var principal = ctx?.User;

        if (userId is null && int.TryParse(principal?.FindFirstValue("sub"), out var uid)) userId = uid;
        if (tenantId is null && int.TryParse(principal?.FindFirstValue("tid"), out var tid)) tenantId = tid;

        db.AuditLogs.Add(new AuditLog
        {
            Action = action,
            EntityType = entityType,
            EntityId = entityId?.ToString(),
            Detail = detail is { Length: > 500 } ? detail[..500] : detail,
            TenantId = tenantId,
            UserId = userId,
            Ip = ctx?.Connection.RemoteIpAddress?.ToString()
        });
    }
}
