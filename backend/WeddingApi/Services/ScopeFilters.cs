using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Models;

namespace WeddingApi.Services;

/// <summary>
/// Berjalan SETELAH otorisasi untuk endpoint customer. Tidak mempercayai klaim token begitu saja:
/// keanggotaan (Membership) dan status tenant diperiksa ulang ke database pada setiap request,
/// sehingga akun yang dicabut/ditangguhkan langsung kehilangan akses tanpa menunggu token kedaluwarsa.
/// </summary>
public class TenantScopeFilter(AppDbContext db, TenantScope scope) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var principal = context.HttpContext.User;
        if (!int.TryParse(principal.FindFirstValue("sub"), out var userId) ||
            !int.TryParse(principal.FindFirstValue("tid"), out var tenantId))
        {
            context.Result = Problem(StatusCodes.Status403Forbidden, "Akses ditolak.");
            return;
        }

        var ct = context.HttpContext.RequestAborted;
        var tenantStatus = await db.Memberships.AsNoTracking()
            .Where(m => m.UserId == userId && m.TenantId == tenantId)
            .Select(m => (TenantStatus?)m.Tenant!.Status)
            .FirstOrDefaultAsync(ct);

        if (tenantStatus is null)
        {
            context.Result = Problem(StatusCodes.Status403Forbidden, "Akses ke organisasi ini tidak tersedia.");
            return;
        }
        if (tenantStatus != TenantStatus.Active)
        {
            context.Result = Problem(StatusCodes.Status403Forbidden, "Akun organisasi ditangguhkan. Hubungi pengelola platform.");
            return;
        }

        scope.TenantId = tenantId;
        scope.UserId = userId;
        await next();
    }

    internal static ObjectResult Problem(int status, string title) =>
        new(new ProblemDetails { Status = status, Title = title }) { StatusCode = status };
}

/// <summary>
/// Untuk rute /api/app/invitations/{invitationId}/...: memastikan undangan itu milik tenant aktif.
/// Karena query filter tenant aktif, undangan milik tenant lain tampil sebagai "tidak ditemukan" (404),
/// bukan "dilarang" (403), agar keberadaan ID tidak bisa ditebak.
/// </summary>
public class InvitationScopeFilter(AppDbContext db) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!int.TryParse(context.RouteData.Values["invitationId"]?.ToString(), out var invitationId) ||
            !await db.Invitations.AsNoTracking().AnyAsync(i => i.Id == invitationId, context.HttpContext.RequestAborted))
        {
            context.Result = TenantScopeFilter.Problem(StatusCodes.Status404NotFound, "Undangan tidak ditemukan.");
            return;
        }
        await next();
    }
}

/// <summary>
/// Membuka pembatasan tenant. Dipasang HANYA pada controller publik (data dicari lewat slug undangan yang terbit)
/// dan panel platform (sudah dibatasi policy SuperAdmin).
/// </summary>
public class BypassScopeFilter(TenantScope scope) : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context) => scope.Bypass = true;
    public void OnActionExecuted(ActionExecutedContext context) { }
}
