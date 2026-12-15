using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Dtos;
using WeddingApi.Models;
using WeddingApi.Services;

namespace WeddingApi.Controllers;

/// <summary>Panel pengelola platform. Hanya peran SuperAdmin (policy diterapkan di kelas dasar).</summary>
[Route("api/platform")]
public class PlatformController(AppDbContext db, AuditService audit) : PlatformControllerBase(db)
{
    [HttpGet("overview")]
    public async Task<PlatformOverviewDto> Overview(CancellationToken ct) => new(
        Tenants: await Db.Tenants.CountAsync(ct),
        SuspendedTenants: await Db.Tenants.CountAsync(t => t.Status == TenantStatus.Suspended, ct),
        Invitations: await Db.Invitations.CountAsync(ct),
        PublishedInvitations: await Db.Invitations.CountAsync(i => i.Status == InvitationStatus.Published, ct),
        Guests: await Db.Guests.CountAsync(ct),
        Rsvps: await Db.Rsvps.CountAsync(ct));

    [HttpGet("tenants")]
    public async Task<PagedResult<TenantAdminDto>> Tenants(
        [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = Db.Tenants.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(t => t.Name.ToLower().Contains(s) ||
                             Db.Memberships.Any(m => m.TenantId == t.Id && m.User!.Email.Contains(s)));
        }

        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(t => t.Name).ThenBy(t => t.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(t => new TenantAdminDto(
                t.Id, t.Name, t.Status, t.CreatedAt,
                Db.Memberships.Where(m => m.TenantId == t.Id).OrderBy(m => m.Id).Select(m => m.User!.Email).FirstOrDefault(),
                Db.Invitations.Count(i => i.TenantId == t.Id),
                Db.Invitations.Count(i => i.TenantId == t.Id && i.Status == InvitationStatus.Published)))
            .ToListAsync(ct);

        return new PagedResult<TenantAdminDto>(items, total, page, pageSize);
    }

    /// <summary>Tangguhkan/aktifkan tenant. Tenant ditangguhkan: login customer dan semua undangannya (publik) ditutup.</summary>
    [HttpPatch("tenants/{id:int}/status")]
    public async Task<IActionResult> SetTenantStatus(int id, [FromBody] TenantStatusInput input, CancellationToken ct)
    {
        var t = await Db.Tenants.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (t is null) return NotFound();

        var target = input.Status!.Value;
        if (t.Status != target)
        {
            audit.Log("tenant.status", nameof(Tenant), t.Id, $"{t.Status} -> {target}", tenantId: t.Id);
            t.Status = target;
            await Db.SaveChangesAsync(ct);
        }
        return NoContent();
    }

    [HttpGet("audit")]
    public async Task<PagedResult<AuditLogDto>> Audit(
        [FromQuery] int? tenantId, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);
        var q = Db.AuditLogs.AsNoTracking().AsQueryable();
        if (tenantId is int t) q = q.Where(a => a.TenantId == t);

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(a => a.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(a => new AuditLogDto(a.Id, a.TenantId, a.UserId, a.Action, a.EntityType, a.EntityId, a.Detail, a.Ip, a.CreatedAt))
            .ToListAsync(ct);
        return new PagedResult<AuditLogDto>(items, total, page, pageSize);
    }
}
