using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Models;

namespace WeddingApi.Services;

public record PlanLimits(int MaxInvitations, int MaxGuestsPerInvitation, int MaxPhotosPerInvitation, bool AllowPremiumTemplates);

public record EffectivePlan(Plan Plan, Subscription? Subscription)
{
    public PlanLimits Limits => new(Plan.MaxInvitations, Plan.MaxGuestsPerInvitation, Plan.MaxPhotosPerInvitation, Plan.AllowPremiumTemplates);
    public bool IsFree => Subscription is null;
}

/// <summary>
/// Satu-satunya tempat yang menentukan paket efektif dan batasnya. Setiap Check* mengembalikan pesan galat
/// (null = boleh). Controller menolak dengan 409 + code "plan_limit". Dipanggil di server; UI hanya menampilkan.
/// </summary>
public class PlanService(AppDbContext db)
{
    public const string FreeKey = "free";

    /// <summary>Paket yang berlaku sekarang untuk tenant. Langganan kedaluwarsa otomatis kembali ke paket gratis.</summary>
    public async Task<EffectivePlan> GetEffectiveAsync(int tenantId, CancellationToken ct, DateTime? now = null)
    {
        var at = now ?? DateTime.UtcNow;
        var sub = await db.Subscriptions.Include(s => s.Plan)
            .Where(s => s.TenantId == tenantId && s.Status == SubscriptionStatus.Active && s.StartsAt <= at && (s.EndsAt == null || s.EndsAt > at))
            .OrderByDescending(s => s.StartsAt).ThenByDescending(s => s.Id)
            .FirstOrDefaultAsync(ct);
        if (sub?.Plan is not null) return new EffectivePlan(sub.Plan, sub);

        var free = await db.Plans.AsNoTracking().FirstOrDefaultAsync(p => p.Key == FreeKey, ct) ?? DefaultFree();
        return new EffectivePlan(free, null);
    }

    /// <summary>Cadangan bila baris "free" hilang dari database (tidak seharusnya terjadi; seed menjaganya).</summary>
    public static Plan DefaultFree() => new()
    {
        Key = FreeKey, Name = "Gratis", Description = "Paket dasar.",
        MaxInvitations = 1, MaxGuestsPerInvitation = 50, MaxPhotosPerInvitation = 10, AllowPremiumTemplates = false
    };

    public async Task<string?> CheckInvitationAsync(int tenantId, CancellationToken ct)
    {
        var plan = await GetEffectiveAsync(tenantId, ct);
        var used = await db.Invitations.CountAsync(i => i.TenantId == tenantId && i.Status != InvitationStatus.Archived, ct);
        return used >= plan.Plan.MaxInvitations
            ? $"Paket {plan.Plan.Name} dibatasi {plan.Plan.MaxInvitations} undangan aktif. Arsipkan undangan lama atau tingkatkan paket."
            : null;
    }

    public async Task<string?> CheckGuestsAsync(int tenantId, int invitationId, int adding, CancellationToken ct)
    {
        var plan = await GetEffectiveAsync(tenantId, ct);
        var current = await db.Guests.CountAsync(g => g.InvitationId == invitationId, ct);
        return current + adding > plan.Plan.MaxGuestsPerInvitation
            ? $"Paket {plan.Plan.Name} dibatasi {plan.Plan.MaxGuestsPerInvitation} tamu per undangan. Tingkatkan paket untuk menambah tamu."
            : null;
    }

    public async Task<string?> CheckPhotosAsync(int tenantId, int invitationId, CancellationToken ct)
    {
        var plan = await GetEffectiveAsync(tenantId, ct);
        var current = await db.Photos.CountAsync(p => p.InvitationId == invitationId, ct);
        return current >= plan.Plan.MaxPhotosPerInvitation
            ? $"Paket {plan.Plan.Name} dibatasi {plan.Plan.MaxPhotosPerInvitation} foto galeri. Tingkatkan paket untuk menambah foto."
            : null;
    }

    /// <summary>Memilih template/tema premium (yang belum dipakai desain ini) butuh paket yang mengizinkannya.</summary>
    public async Task<string?> CheckPremiumChoiceAsync(int tenantId, bool templatePremium, bool themePremium, CancellationToken ct)
    {
        if (!templatePremium && !themePremium) return null;
        var plan = await GetEffectiveAsync(tenantId, ct);
        return plan.Plan.AllowPremiumTemplates
            ? null
            : $"Template/tema premium tidak termasuk paket {plan.Plan.Name}. Tingkatkan paket untuk memakainya.";
    }

    /// <summary>
    /// Terbit/terbit ulang membekukan desain saat ini. Bila desain memakai template/tema premium, paket harus mengizinkannya.
    /// Undangan yang SUDAH terbit tetap tayang walau langganan berakhir (snapshot tidak dicabut).
    /// </summary>
    public async Task<string?> CheckPublishAsync(int tenantId, int invitationId, CancellationToken ct)
    {
        var d = await db.Designs.AsNoTracking()
            .Where(x => x.InvitationId == invitationId)
            .Select(x => new { T = x.TemplateVersion!.Template!.IsPremium, Th = x.Theme!.IsPremium })
            .FirstOrDefaultAsync(ct);
        return d is null ? null : await CheckPremiumChoiceAsync(tenantId, d.T, d.Th, ct);
    }
}
