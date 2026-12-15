using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Dtos;
using WeddingApi.Models;
using WeddingApi.Services;

namespace WeddingApi.Controllers;

[ApiController, Authorize(Policy = "Admin")]
[Route("api/admin/guests")]
public class AdminGuestsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<PagedResult<GuestAdminDto>> List(
        [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = db.Guests.AsNoTracking().AsQueryable();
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
    public async Task<ActionResult<GuestAdminDto>> Create([FromBody] GuestInput input, CancellationToken ct)
    {
        var g = NewGuest(input);
        db.Guests.Add(g);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(List), ToDto(g));
    }

    /// <summary>Tambah banyak tamu sekaligus (impor dari daftar).</summary>
    [HttpPost("bulk")]
    public async Task<ActionResult<object>> Bulk([FromBody] BulkGuestInput input, CancellationToken ct)
    {
        var guests = input.Guests.Select(NewGuest).ToList();
        db.Guests.AddRange(guests);
        await db.SaveChangesAsync(ct);
        return new { created = guests.Count };
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<GuestAdminDto>> Update(int id, [FromBody] GuestInput input, CancellationToken ct)
    {
        var g = await db.Guests.Include(x => x.Rsvp).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (g is null) return NotFound();
        g.Name = input.Name.Trim();
        g.Phone = Clean(input.Phone);
        g.Group = Clean(input.Group);
        g.MaxGuests = input.MaxGuests;
        await db.SaveChangesAsync(ct);
        return ToDto(g);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var g = await db.Guests.Include(x => x.Rsvp).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (g is null) return NotFound();
        db.Guests.Remove(g);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Buat ulang tautan personal bila tautan lama bocor.</summary>
    [HttpPost("{id:int}/regenerate-link")]
    public async Task<ActionResult<GuestAdminDto>> Regenerate(int id, CancellationToken ct)
    {
        var g = await db.Guests.Include(x => x.Rsvp).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (g is null) return NotFound();
        g.Slug = SlugGenerator.Create();
        await db.SaveChangesAsync(ct);
        return ToDto(g);
    }

    private static Guest NewGuest(GuestInput i) => new()
    {
        Name = i.Name.Trim(), Phone = Clean(i.Phone), Group = Clean(i.Group),
        MaxGuests = i.MaxGuests, Slug = SlugGenerator.Create()
    };

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static GuestAdminDto ToDto(Guest g) => new(
        g.Id, g.Name, g.Slug, g.Phone, g.Group, g.MaxGuests, g.CreatedAt, g.Rsvp?.Attending, g.Rsvp?.GuestCount);
}

[ApiController, Authorize(Policy = "Admin")]
[Route("api/admin")]
public class AdminResponsesController(AppDbContext db) : ControllerBase
{
    [HttpGet("dashboard")]
    public async Task<DashboardDto> Dashboard(CancellationToken ct) => new(
        Guests: await db.Guests.CountAsync(ct),
        GuestsResponded: await db.Rsvps.CountAsync(r => r.GuestId != null, ct),
        RsvpYes: await db.Rsvps.CountAsync(r => r.Attending, ct),
        RsvpNo: await db.Rsvps.CountAsync(r => !r.Attending, ct),
        Attendees: await db.Rsvps.Where(r => r.Attending).SumAsync(r => (int?)r.GuestCount, ct) ?? 0,
        WishesApproved: await db.Wishes.CountAsync(w => w.Status == WishStatus.Approved, ct),
        WishesPending: await db.Wishes.CountAsync(w => w.Status == WishStatus.Pending, ct),
        WishesHidden: await db.Wishes.CountAsync(w => w.Status == WishStatus.Hidden, ct),
        Photos: await db.Photos.CountAsync(ct));

    // ---------- RSVP ----------

    [HttpGet("rsvps")]
    public async Task<PagedResult<RsvpAdminDto>> ListRsvps(
        [FromQuery] bool? attending, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var q = db.Rsvps.AsNoTracking().AsQueryable();
        if (attending is { } a) q = q.Where(r => r.Attending == a);

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(r => r.UpdatedAt).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(r => new RsvpAdminDto(r.Id, r.Name, r.Attending, r.GuestCount, r.GuestId, r.CreatedAt, r.UpdatedAt))
            .ToListAsync(ct);
        return new PagedResult<RsvpAdminDto>(items, total, page, pageSize);
    }

    [HttpDelete("rsvps/{id:int}")]
    public async Task<IActionResult> DeleteRsvp(int id, CancellationToken ct) =>
        await db.Rsvps.Where(r => r.Id == id).ExecuteDeleteAsync(ct) == 0 ? NotFound() : NoContent();

    [HttpGet("rsvps/export")]
    public async Task<IActionResult> ExportRsvps(CancellationToken ct)
    {
        var rows = await db.Rsvps.AsNoTracking().OrderBy(r => r.Name).ToListAsync(ct);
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
        [FromQuery] WishStatus? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var q = db.Wishes.AsNoTracking().AsQueryable();
        if (status is { } s) q = q.Where(w => w.Status == s);

        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(w => w.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(w => new WishAdminDto(w.Id, w.Name, w.Message, w.Status.ToString(), w.CreatedAt))
            .ToListAsync(ct);
        return new PagedResult<WishAdminDto>(items, total, page, pageSize);
    }

    [HttpPatch("wishes/{id:int}/status")]
    public async Task<IActionResult> SetWishStatus(int id, [FromBody] WishStatusInput input, CancellationToken ct)
    {
        var n = await db.Wishes.Where(w => w.Id == id).ExecuteUpdateAsync(s => s.SetProperty(w => w.Status, input.Status), ct);
        return n == 0 ? NotFound() : NoContent();
    }

    [HttpDelete("wishes/{id:int}")]
    public async Task<IActionResult> DeleteWish(int id, CancellationToken ct) =>
        await db.Wishes.Where(w => w.Id == id).ExecuteDeleteAsync(ct) == 0 ? NotFound() : NoContent();

    // Escape CSV + cegah formula injection di Excel/Sheets (sel yang diawali = + - @).
    private static string Csv(string v)
    {
        if (v.Length > 0 && "=+-@\t\r".Contains(v[0])) v = "'" + v;
        return "\"" + v.Replace("\"", "\"\"") + "\"";
    }
}
