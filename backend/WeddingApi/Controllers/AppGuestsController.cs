using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Dtos;
using WeddingApi.Models;
using WeddingApi.Services;

namespace WeddingApi.Controllers;

[Route("api/app/invitations/{invitationId:int}/guests")]
public class AppGuestsController(AppDbContext db, TenantScope scope, AuditService audit, IConfiguration config)
    : InvitationControllerBase(db, scope)
{
    [HttpGet]
    public async Task<PagedResult<GuestAdminDto>> List(
        int invitationId, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = Db.Guests.AsNoTracking().Where(g => g.InvitationId == invitationId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(g => g.Name.ToLower().Contains(s) || (g.Group != null && g.Group.ToLower().Contains(s)));
        }

        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(g => g.Name).ThenBy(g => g.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(g => new GuestAdminDto(
                g.Id, g.Name, g.Slug, g.Phone, g.Group, g.MaxGuests, g.CreatedAt,
                g.Rsvp == null ? (bool?)null : g.Rsvp.Attending,
                g.Rsvp == null ? (int?)null : g.Rsvp.GuestCount))
            .ToListAsync(ct);

        return new PagedResult<GuestAdminDto>(items, total, page, pageSize);
    }

    [HttpPost]
    public async Task<ActionResult<GuestAdminDto>> Create(int invitationId, [FromBody] GuestInput input, CancellationToken ct)
    {
        if (await OverLimit(invitationId, 1, ct) is { } limit) return limit;
        var g = NewGuest(invitationId, input);
        Db.Guests.Add(g);
        await Db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, ToDto(g));
    }

    /// <summary>Tambah banyak tamu sekaligus (impor dari daftar).</summary>
    [HttpPost("bulk")]
    public async Task<ActionResult<object>> Bulk(int invitationId, [FromBody] BulkGuestInput input, CancellationToken ct)
    {
        if (await OverLimit(invitationId, input.Guests.Count, ct) is { } limit) return limit;
        var guests = input.Guests.Select(i => NewGuest(invitationId, i)).ToList();
        Db.Guests.AddRange(guests);
        await Db.SaveChangesAsync(ct);
        return new { created = guests.Count };
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<GuestAdminDto>> Update(int invitationId, int id, [FromBody] GuestInput input, CancellationToken ct)
    {
        var g = await Db.Guests.Include(x => x.Rsvp).FirstOrDefaultAsync(x => x.Id == id && x.InvitationId == invitationId, ct);
        if (g is null) return NotFound();
        g.Name = input.Name.Trim();
        g.Phone = Clean(input.Phone);
        g.Group = Clean(input.Group);
        g.MaxGuests = input.MaxGuests;
        await Db.SaveChangesAsync(ct);
        return ToDto(g);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int invitationId, int id, CancellationToken ct)
    {
        var g = await Db.Guests.Include(x => x.Rsvp).FirstOrDefaultAsync(x => x.Id == id && x.InvitationId == invitationId, ct);
        if (g is null) return NotFound();
        Db.Guests.Remove(g);
        audit.Log("guest.delete", nameof(Guest), g.Id, g.Name);
        await Db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Buat ulang tautan personal bila tautan lama bocor.</summary>
    [HttpPost("{id:int}/regenerate-link")]
    public async Task<ActionResult<GuestAdminDto>> Regenerate(int invitationId, int id, CancellationToken ct)
    {
        var g = await Db.Guests.Include(x => x.Rsvp).FirstOrDefaultAsync(x => x.Id == id && x.InvitationId == invitationId, ct);
        if (g is null) return NotFound();
        g.Slug = SlugGenerator.Create();
        audit.Log("guest.regenerate_link", nameof(Guest), g.Id);
        await Db.SaveChangesAsync(ct);
        return ToDto(g);
    }

    // Batas sementara sampai fitur paket (Plan) tersedia; diperiksa di server.
    private async Task<ActionResult?> OverLimit(int invitationId, int adding, CancellationToken ct)
    {
        var max = config.GetValue("Limits:MaxGuestsPerInvitation", 500);
        var current = await Db.Guests.CountAsync(g => g.InvitationId == invitationId, ct);
        return current + adding > max ? Fail(409, $"Batas {max} tamu per undangan tercapai.") : null;
    }

    private Guest NewGuest(int invitationId, GuestInput i) => new()
    {
        TenantId = TenantId, InvitationId = invitationId,
        Name = i.Name.Trim(), Phone = Clean(i.Phone), Group = Clean(i.Group),
        MaxGuests = i.MaxGuests, Slug = SlugGenerator.Create()
    };

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static GuestAdminDto ToDto(Guest g) => new(
        g.Id, g.Name, g.Slug, g.Phone, g.Group, g.MaxGuests, g.CreatedAt, g.Rsvp?.Attending, g.Rsvp?.GuestCount);
}

[Route("api/app/invitations/{invitationId:int}")]
public class AppResponsesController(AppDbContext db, TenantScope scope) : InvitationControllerBase(db, scope)
{
    [HttpGet("dashboard")]
    public async Task<DashboardDto> Dashboard(int invitationId, CancellationToken ct)
    {
        var rsvps = Db.Rsvps.Where(r => r.InvitationId == invitationId);
        var wishes = Db.Wishes.Where(w => w.InvitationId == invitationId);
        return new DashboardDto(
            Guests: await Db.Guests.CountAsync(g => g.InvitationId == invitationId, ct),
            GuestsResponded: await rsvps.CountAsync(r => r.GuestId != null, ct),
            RsvpYes: await rsvps.CountAsync(r => r.Attending, ct),
            RsvpNo: await rsvps.CountAsync(r => !r.Attending, ct),
            Attendees: await rsvps.Where(r => r.Attending).SumAsync(r => (int?)r.GuestCount, ct) ?? 0,
            WishesApproved: await wishes.CountAsync(w => w.Status == WishStatus.Approved, ct),
            WishesPending: await wishes.CountAsync(w => w.Status == WishStatus.Pending, ct),
            WishesHidden: await wishes.CountAsync(w => w.Status == WishStatus.Hidden, ct),
            Photos: await Db.Photos.CountAsync(p => p.InvitationId == invitationId, ct));
    }

    // ---------- RSVP ----------

    [HttpGet("rsvps")]
    public async Task<PagedResult<RsvpAdminDto>> ListRsvps(
        int invitationId, [FromQuery] bool? attending, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var q = Db.Rsvps.AsNoTracking().Where(r => r.InvitationId == invitationId);
        if (attending is { } a) q = q.Where(r => r.Attending == a);

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(r => r.UpdatedAt).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(r => new RsvpAdminDto(r.Id, r.Name, r.Attending, r.GuestCount, r.GuestId, r.CreatedAt, r.UpdatedAt))
            .ToListAsync(ct);
        return new PagedResult<RsvpAdminDto>(items, total, page, pageSize);
    }

    [HttpDelete("rsvps/{id:int}")]
    public async Task<IActionResult> DeleteRsvp(int invitationId, int id, CancellationToken ct) =>
        await Db.Rsvps.Where(r => r.Id == id && r.InvitationId == invitationId).ExecuteDeleteAsync(ct) == 0
            ? NotFound() : NoContent();

    [HttpGet("rsvps/export")]
    public async Task<IActionResult> ExportRsvps(int invitationId, CancellationToken ct)
    {
        var rows = await Db.Rsvps.AsNoTracking().Where(r => r.InvitationId == invitationId).OrderBy(r => r.Name).ToListAsync(ct);
        var sb = new StringBuilder("Nama,Kehadiran,Jumlah Tamu,Diperbarui (UTC)\r\n");
        foreach (var r in rows)
            sb.Append(Csv(r.Name)).Append(',').Append(r.Attending ? "Hadir" : "Tidak hadir").Append(',')
              .Append(r.GuestCount).Append(',').Append(r.UpdatedAt.ToString("yyyy-MM-dd HH:mm")).Append("\r\n");

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray(); // BOM agar Excel membaca UTF-8
        return File(bytes, "text/csv; charset=utf-8", "rsvp.csv");
    }

    // ---------- Ucapan ----------

    [HttpGet("wishes")]
    public async Task<PagedResult<WishAdminDto>> ListWishes(
        int invitationId, [FromQuery] WishStatus? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var q = Db.Wishes.AsNoTracking().Where(w => w.InvitationId == invitationId);
        if (status is { } s) q = q.Where(w => w.Status == s);

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(w => w.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(w => new WishAdminDto(w.Id, w.Name, w.Message, w.Status, w.CreatedAt))
            .ToListAsync(ct);
        return new PagedResult<WishAdminDto>(items, total, page, pageSize);
    }

    [HttpPatch("wishes/{id:int}/status")]
    public async Task<IActionResult> SetWishStatus(int invitationId, int id, [FromBody] WishStatusInput input, CancellationToken ct)
    {
        var n = await Db.Wishes.Where(w => w.Id == id && w.InvitationId == invitationId)
            .ExecuteUpdateAsync(s => s.SetProperty(w => w.Status, input.Status), ct);
        return n == 0 ? NotFound() : NoContent();
    }

    [HttpDelete("wishes/{id:int}")]
    public async Task<IActionResult> DeleteWish(int invitationId, int id, CancellationToken ct) =>
        await Db.Wishes.Where(w => w.Id == id && w.InvitationId == invitationId).ExecuteDeleteAsync(ct) == 0
            ? NotFound() : NoContent();

    // Escape CSV + cegah formula injection di Excel/Sheets (sel yang diawali = + - @).
    private static string Csv(string v)
    {
        if (v.Length > 0 && "=+-@\t\r".Contains(v[0])) v = "'" + v;
        return "\"" + v.Replace("\"", "\"\"") + "\"";
    }
}
