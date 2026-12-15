using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Dtos;
using WeddingApi.Models;
using WeddingApi.Services;

namespace WeddingApi.Controllers;

[ApiController]
[Route("api/public")]
public class PublicController(AppDbContext db, IConfiguration config) : ControllerBase
{
    /// <summary>Seluruh isi undangan. Bila token tamu (?g=) valid, sertakan data tamu.</summary>
    [HttpGet("invitation")]
    public async Task<ActionResult<InvitationDto>> GetInvitation([FromQuery] string? g, CancellationToken ct)
    {
        var settings = await db.Settings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (settings is null) return NotFound(new ProblemDetails { Title = "Undangan belum disiapkan." });

        var events = (await db.Events.AsNoTracking().ToListAsync(ct))
            .OrderBy(e => e.EventDate).ThenBy(e => e.StartTime)
            .Select(e => EventMapper.ToDto(e, settings.UtcOffsetMinutes)).ToList();

        var story = await db.Story.AsNoTracking().OrderBy(s => s.SortOrder).ThenBy(s => s.Id)
            .Select(s => new StoryDto(s.Id, s.Title, s.DateLabel, s.Body, s.SortOrder)).ToListAsync(ct);

        var photos = await db.Photos.AsNoTracking().OrderBy(p => p.SortOrder).ThenBy(p => p.Id)
            .Select(p => new PhotoDto(p.Id, p.Url, p.Caption, p.SortOrder)).ToListAsync(ct);

        var gifts = await db.Gifts.AsNoTracking().OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
            .Select(x => new GiftDto(x.Id, x.Bank, x.AccountNumber, x.AccountHolder, x.SortOrder)).ToListAsync(ct);

        GuestPublicDto? guest = null;
        if (IsValidToken(g))
        {
            guest = await db.Guests.AsNoTracking().Where(x => x.Slug == g)
                .Select(x => new GuestPublicDto(
                    x.Name, x.MaxGuests, x.Rsvp != null,
                    x.Rsvp == null ? null : x.Rsvp.Attending,
                    x.Rsvp == null ? null : x.Rsvp.GuestCount))
                .FirstOrDefaultAsync(ct);
        }

        return new InvitationDto(SettingsDto.From(settings), events, story, photos, gifts, guest);
    }

    /// <summary>Ucapan yang sudah disetujui, terbaru lebih dulu.</summary>
    [HttpGet("wishes")]
    public async Task<ActionResult<PagedResult<WishPublicDto>>> GetWishes(
        [FromQuery] int page = 1, [FromQuery] int pageSize = 10, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 30);

        var q = db.Wishes.AsNoTracking().Where(w => w.Status == WishStatus.Approved);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(w => w.CreatedAt).ThenByDescending(w => w.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(w => new WishPublicDto(w.Id, w.Name, w.Message, w.CreatedAt)).ToListAsync(ct);

        return new PagedResult<WishPublicDto>(items, total, page, pageSize);
    }

    /// <summary>Konfirmasi kehadiran + ucapan opsional (satu form).</summary>
    [HttpPost("rsvp")]
    [EnableRateLimiting("public-write")]
    public async Task<IActionResult> SubmitRsvp([FromBody] RsvpRequest req, CancellationToken ct)
    {
        // Honeypot: bot biasanya mengisi semua field. Balas sukses agar bot tidak belajar.
        if (!string.IsNullOrWhiteSpace(req.Website)) return Ok(new { ok = true, wishStatus = "Hidden" });

        Guest? guest = null;
        if (IsValidToken(req.GuestToken))
            guest = await db.Guests.Include(x => x.Rsvp).FirstOrDefaultAsync(x => x.Slug == req.GuestToken, ct);

        var displayName = CollapseWhitespace(req.Name);
        if (displayName.Length < 2)
        {
            ModelState.AddModelError(nameof(req.Name), "Nama minimal 2 karakter.");
            return ValidationProblem(ModelState);
        }

        var maxGuests = guest?.MaxGuests ?? 5;
        var count = req.Attending ? req.GuestCount : 0;
        if (req.Attending && (count < 1 || count > maxGuests))
        {
            ModelState.AddModelError(nameof(req.GuestCount), $"Jumlah tamu harus antara 1 dan {maxGuests}.");
            return ValidationProblem(ModelState);
        }

        // Upsert RSVP: tamu bertautan -> satu RSVP per tamu; anonim -> cocokkan nama.
        Rsvp? rsvp;
        if (guest is not null) rsvp = guest.Rsvp;
        else
        {
            var lower = displayName.ToLower();
            rsvp = await db.Rsvps.FirstOrDefaultAsync(r => r.GuestId == null && r.Name.ToLower() == lower, ct);
        }

        if (rsvp is null)
        {
            rsvp = new Rsvp { GuestId = guest?.Id, Name = guest?.Name ?? displayName };
            db.Rsvps.Add(rsvp);
        }
        rsvp.Attending = req.Attending;
        rsvp.GuestCount = count;
        rsvp.UpdatedAt = DateTime.UtcNow;

        var message = CollapseWhitespace(req.Message ?? "");
        var wishStatus = (WishStatus?)null;
        if (message.Length > 0)
        {
            var duplicate = await db.Wishes.AnyAsync(w => w.Name == displayName && w.Message == message, ct);
            if (!duplicate)
            {
                wishStatus = config.GetValue("Moderation:AutoApproveWishes", true) ? WishStatus.Approved : WishStatus.Pending;
                db.Wishes.Add(new Wish { GuestId = guest?.Id, Name = displayName, Message = message, Status = wishStatus.Value });
            }
        }

        await db.SaveChangesAsync(ct);
        return Ok(new { ok = true, wishStatus = wishStatus?.ToString() });
    }

    private static bool IsValidToken(string? t) =>
        !string.IsNullOrEmpty(t) && t.Length is >= 6 and <= 32 && t.All(c => char.IsAsciiLetterOrDigit(c));

    private static string CollapseWhitespace(string s) =>
        string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
