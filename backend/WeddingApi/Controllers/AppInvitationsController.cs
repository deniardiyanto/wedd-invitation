using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Dtos;
using WeddingApi.Models;
using WeddingApi.Services;

namespace WeddingApi.Controllers;

/// <summary>Daftar dan siklus hidup undangan milik tenant aktif (draft → terbit → nonaktif → arsip).</summary>
[Route("api/app/invitations")]
public class AppInvitationsController(AppDbContext db, TenantScope scope, AuditService audit, IConfiguration config, DesignService design)
    : TenantControllerBase(db, scope)
{
    private static readonly Dictionary<InvitationStatus, InvitationStatus[]> Transitions = new()
    {
        [InvitationStatus.Draft] = [InvitationStatus.Published, InvitationStatus.Archived],
        [InvitationStatus.Published] = [InvitationStatus.Disabled, InvitationStatus.Archived],
        [InvitationStatus.Disabled] = [InvitationStatus.Published, InvitationStatus.Archived],
        [InvitationStatus.Archived] = [InvitationStatus.Draft]
    };

    private static InvitationDetailDto ToDetail(Invitation i) => new(
        i.Id, i.Slug, i.Title, i.Status, i.AutoApproveWishes, $"/i/{i.Slug}", i.CreatedAt, i.UpdatedAt, i.PublishedAt);

    private async Task<InvitationDetailDto> DetailAsync(Invitation i, CancellationToken ct)
    {
        var (number, unpublished) = await design.StatusAsync(i, ct);
        return ToDetail(i) with { PublishedNumber = number, HasUnpublishedChanges = unpublished };
    }

    private int? UserId => int.TryParse(User.FindFirst("sub")?.Value, out var id) ? id : null;

    [HttpGet]
    public async Task<IReadOnlyList<InvitationSummaryDto>> List(CancellationToken ct) =>
        await Db.Invitations.AsNoTracking()
            .OrderByDescending(i => i.UpdatedAt)
            .Select(i => new InvitationSummaryDto(
                i.Id, i.Slug, i.Title, i.Status, i.CreatedAt, i.UpdatedAt, i.PublishedAt,
                Db.Guests.Count(g => g.InvitationId == i.Id)))
            .ToListAsync(ct);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<InvitationDetailDto>> Get(int id, CancellationToken ct)
    {
        var inv = await Db.Invitations.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct);
        return inv is null ? Fail(404, "Undangan tidak ditemukan.") : await DetailAsync(inv, ct);
    }

    [HttpPost]
    public async Task<ActionResult<InvitationDetailDto>> Create([FromBody] InvitationCreateInput input, CancellationToken ct)
    {
        // Batas sementara sampai fitur paket (Plan) tersedia. Diperiksa di server, bukan di UI.
        var max = config.GetValue("Limits:MaxInvitationsPerTenant", 3);
        var used = await Db.Invitations.CountAsync(i => i.Status != InvitationStatus.Archived, ct);
        if (used >= max)
            return Fail(409, $"Batas {max} undangan aktif tercapai. Arsipkan undangan lama atau tingkatkan paket.");

        var title = input.Title.Trim();
        var requested = InvitationSlug.Normalize(input.Slug);
        string slug;

        if (requested.Length > 0)
        {
            var error = InvitationSlug.Validate(requested);
            if (error is not null) return SlugError(error);
            if (await SlugTaken(requested, null, ct)) return SlugError("Alamat sudah dipakai. Pilih yang lain.");
            slug = requested;
        }
        else
        {
            slug = InvitationSlug.FromTitle(title);
            for (var i = 0; i < 5 && await SlugTaken(slug, null, ct); i++)
                slug = InvitationSlug.WithSuffix(InvitationSlug.FromTitle(title));
        }

        var inv = new Invitation
        {
            TenantId = TenantId,
            Slug = slug,
            Title = title,
            AutoApproveWishes = config.GetValue("Moderation:AutoApproveWishes", true)
        };
        Db.Invitations.Add(inv);
        audit.Log("invitation.create", nameof(Invitation), null, slug);

        try
        {
            await Db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return SlugError("Alamat sudah dipakai. Pilih yang lain."); // balapan pada indeks unik
        }
        return StatusCode(StatusCodes.Status201Created, ToDetail(inv));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<InvitationDetailDto>> Update(int id, [FromBody] InvitationUpdateInput input, CancellationToken ct)
    {
        var inv = await Db.Invitations.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (inv is null) return Fail(404, "Undangan tidak ditemukan.");

        var slug = InvitationSlug.Normalize(input.Slug);
        if (slug != inv.Slug)
        {
            if (inv.Status == InvitationStatus.Published)
                return Fail(409, "Alamat tidak dapat diubah saat undangan terbit (tautan yang sudah dibagikan akan rusak). Nonaktifkan dulu.");
            var error = InvitationSlug.Validate(slug);
            if (error is not null) return SlugError(error);
            if (await SlugTaken(slug, inv.Id, ct)) return SlugError("Alamat sudah dipakai. Pilih yang lain.");
            inv.Slug = slug;
        }

        inv.Title = input.Title.Trim();
        inv.AutoApproveWishes = input.AutoApproveWishes;
        inv.UpdatedAt = DateTime.UtcNow;
        audit.Log("invitation.update", nameof(Invitation), inv.Id);

        try
        {
            await Db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return SlugError("Alamat sudah dipakai. Pilih yang lain.");
        }
        return await DetailAsync(inv, ct);
    }

    /// <summary>Terbitkan, nonaktifkan, arsipkan, atau pulihkan ke draft.</summary>
    [HttpPost("{id:int}/status")]
    public async Task<ActionResult<InvitationDetailDto>> SetStatus(int id, [FromBody] InvitationStatusInput input, CancellationToken ct)
    {
        var inv = await Db.Invitations.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (inv is null) return Fail(404, "Undangan tidak ditemukan.");

        var target = input.Status!.Value;
        if (target == inv.Status) return await DetailAsync(inv, ct);
        if (!Transitions[inv.Status].Contains(target))
            return Fail(409, $"Status tidak dapat diubah dari {inv.Status} ke {target}.");

        if (target == InvitationStatus.Published)
        {
            var problems = new List<string>();
            var s = await Db.Settings.AsNoTracking().FirstOrDefaultAsync(x => x.InvitationId == id, ct);
            if (s is null || string.IsNullOrWhiteSpace(s.BrideName) || string.IsNullOrWhiteSpace(s.GroomName))
                problems.Add("Nama mempelai belum diisi.");
            if (!await Db.Events.AnyAsync(e => e.InvitationId == id, ct))
                problems.Add("Tambahkan minimal satu acara.");
            if (problems.Count > 0)
            {
                ModelState.AddModelError("status", string.Join(" ", problems));
                return ValidationProblem(ModelState);
            }
            // Membekukan isi + desain saat ini sebagai versi tayang (snapshot).
            try { await design.PublishAsync(inv, UserId, ct); }
            catch (CatalogEmptyException e) { return Fail(409, e.Message); }
        }

        audit.Log("invitation.status", nameof(Invitation), inv.Id, $"{inv.Status} -> {target}");
        inv.Status = target;
        inv.UpdatedAt = DateTime.UtcNow;
        await Db.SaveChangesAsync(ct);
        return await DetailAsync(inv, ct);
    }

    /// <summary>Terbitkan ulang: snapshot baru dari draft saat ini. Hanya untuk undangan yang sedang terbit.</summary>
    [HttpPost("{id:int}/publish")]
    public async Task<ActionResult<InvitationDetailDto>> Republish(int id, CancellationToken ct)
    {
        var inv = await Db.Invitations.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (inv is null) return Fail(404, "Undangan tidak ditemukan.");
        if (inv.Status != InvitationStatus.Published)
            return Fail(409, "Hanya undangan yang sedang terbit yang dapat diterbitkan ulang.");

        try { var pub = await design.PublishAsync(inv, UserId, ct); audit.Log("invitation.republish", nameof(Invitation), inv.Id, $"#{pub.Number}"); }
        catch (CatalogEmptyException e) { return Fail(409, e.Message); }
        inv.UpdatedAt = DateTime.UtcNow;
        await Db.SaveChangesAsync(ct);
        return await DetailAsync(inv, ct);
    }

    // Slug unik di seluruh platform, jadi pemeriksaan ini sengaja melewati filter tenant (hanya mengembalikan boolean).
    private Task<bool> SlugTaken(string slug, int? exceptId, CancellationToken ct) =>
        Db.Invitations.IgnoreQueryFilters().AnyAsync(i => i.Slug == slug && (exceptId == null || i.Id != exceptId), ct);

    private ActionResult SlugError(string message)
    {
        ModelState.AddModelError(nameof(InvitationCreateInput.Slug), message);
        return ValidationProblem(ModelState);
    }
}
