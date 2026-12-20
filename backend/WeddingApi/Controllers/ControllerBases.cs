using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WeddingApi.Data;
using WeddingApi.Services;

namespace WeddingApi.Controllers;

/// <summary>
/// Dasar semua endpoint customer. Urutan: otorisasi (policy Customer: peran CustomerAdmin + klaim tid)
/// → TenantScopeFilter (verifikasi keanggotaan & status tenant ke database) → baru controller dibuat.
/// </summary>
[ApiController]
[Authorize(Policy = "Customer")]
[ServiceFilter(typeof(TenantScopeFilter), Order = 0)]
public abstract class TenantControllerBase(AppDbContext db, TenantScope scope) : ControllerBase
{
    protected AppDbContext Db { get; } = db;
    /// <summary>Tenant aktif (sudah diverifikasi filter). Aman dipakai setelah filter berjalan.</summary>
    protected int TenantId => scope.TenantId
        ?? throw new InvalidOperationException("Tenant belum ditetapkan; TenantScopeFilter tidak berjalan.");

    protected ActionResult Fail(int status, string title) =>
        new ObjectResult(new ProblemDetails { Status = status, Title = title }) { StatusCode = status };

    /// <summary>Batas paket tercapai: 409 dengan code "plan_limit" agar UI bisa menawarkan upgrade.</summary>
    protected ActionResult PlanLimit(string title)
    {
        var p = new ProblemDetails { Status = StatusCodes.Status409Conflict, Title = title };
        p.Extensions["code"] = "plan_limit";
        return new ObjectResult(p) { StatusCode = StatusCodes.Status409Conflict };
    }
}

/// <summary>Dasar endpoint di bawah /api/app/invitations/{invitationId}/…; kepemilikan undangan diperiksa filter.</summary>
[ServiceFilter(typeof(InvitationScopeFilter), Order = 1)]
public abstract class InvitationControllerBase(AppDbContext db, TenantScope scope) : TenantControllerBase(db, scope)
{
}

/// <summary>Dasar endpoint panel platform: hanya Super Admin; pembatasan tenant dilonggarkan.</summary>
[ApiController]
[Authorize(Policy = "SuperAdmin")]
[ServiceFilter(typeof(BypassScopeFilter))]
public abstract class PlatformControllerBase(AppDbContext db) : ControllerBase
{
    protected AppDbContext Db { get; } = db;
}
