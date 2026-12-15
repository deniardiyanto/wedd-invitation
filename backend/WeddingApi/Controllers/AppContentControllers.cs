using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Dtos;
using WeddingApi.Models;
using WeddingApi.Services;

namespace WeddingApi.Controllers;

[Route("api/app/invitations/{invitationId:int}/settings")]
public class AppSettingsController(AppDbContext db, TenantScope scope, AuditService audit) : InvitationControllerBase(db, scope)
{
    [HttpGet]
    public async Task<ActionResult<SettingsDto>> Get(int invitationId, CancellationToken ct) =>
        SettingsDto.From(await GetOrCreate(invitationId, ct));

    [HttpPut]
    public async Task<ActionResult<SettingsDto>> Put(int invitationId, [FromBody] SettingsDto dto, CancellationToken ct)
    {
        var s = await GetOrCreate(invitationId, ct);
        dto.ApplyTo(s);
        audit.Log("settings.update", nameof(WeddingSettings), s.Id);
        await Db.SaveChangesAsync(ct);
        return SettingsDto.From(s);
    }

    private async Task<WeddingSettings> GetOrCreate(int invitationId, CancellationToken ct)
    {
        var s = await Db.Settings.FirstOrDefaultAsync(x => x.InvitationId == invitationId, ct);
        if (s is not null) return s;

        s = SettingsDefaults.Create(invitationId, TenantId);
        Db.Settings.Add(s);
        try
        {
            await Db.SaveChangesAsync(ct);
            return s;
        }
        catch (DbUpdateException)
        {
            // Permintaan lain membuatnya lebih dulu (indeks unik): ambil yang sudah ada.
            Db.Entry(s).State = EntityState.Detached;
            return await Db.Settings.FirstAsync(x => x.InvitationId == invitationId, ct);
        }
    }
}

[Route("api/app/invitations/{invitationId:int}/events")]
public class AppEventsController(AppDbContext db, TenantScope scope) : InvitationControllerBase(db, scope)
{
    private async Task<int> OffsetAsync(int invitationId, CancellationToken ct) =>
        await Db.Settings.Where(s => s.InvitationId == invitationId)
            .Select(s => (int?)s.UtcOffsetMinutes).FirstOrDefaultAsync(ct) ?? 420;

    [HttpGet]
    public async Task<IReadOnlyList<EventDto>> List(int invitationId, CancellationToken ct)
    {
        var offset = await OffsetAsync(invitationId, ct);
        var all = await Db.Events.AsNoTracking().Where(e => e.InvitationId == invitationId).ToListAsync(ct);
        return all.OrderBy(e => e.SortOrder).ThenBy(e => e.EventDate).ThenBy(e => e.StartTime)
            .Select(e => EventMapper.ToDto(e, offset)).ToList();
    }

    [HttpPost]
    public async Task<ActionResult<EventDto>> Create(int invitationId, [FromBody] EventInput input, CancellationToken ct)
    {
        var e = new WeddingEvent { TenantId = TenantId, InvitationId = invitationId };
        if (!TryApply(input, e)) return ValidationProblem(ModelState);
        Db.Events.Add(e);
        await Db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, EventMapper.ToDto(e, await OffsetAsync(invitationId, ct)));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<EventDto>> Update(int invitationId, int id, [FromBody] EventInput input, CancellationToken ct)
    {
        var e = await Db.Events.FirstOrDefaultAsync(x => x.Id == id && x.InvitationId == invitationId, ct);
        if (e is null) return NotFound();
        if (!TryApply(input, e)) return ValidationProblem(ModelState);
        await Db.SaveChangesAsync(ct);
        return EventMapper.ToDto(e, await OffsetAsync(invitationId, ct));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int invitationId, int id, CancellationToken ct) =>
        await Db.Events.Where(e => e.Id == id && e.InvitationId == invitationId).ExecuteDeleteAsync(ct) == 0
            ? NotFound() : NoContent();

    private bool TryApply(EventInput input, WeddingEvent e)
    {
        if (!DateOnly.TryParseExact(input.EventDate, "yyyy-MM-dd", out _))
        {
            ModelState.AddModelError(nameof(input.EventDate), "Tanggal tidak valid.");
            return false;
        }
        EventMapper.Apply(input, e);
        if (e.EndTime is { } end && end <= e.StartTime)
        {
            ModelState.AddModelError(nameof(input.EndTime), "Jam selesai harus setelah jam mulai.");
            return false;
        }
        return true;
    }
}

[Route("api/app/invitations/{invitationId:int}/story")]
public class AppStoryController(AppDbContext db, TenantScope scope) : InvitationControllerBase(db, scope)
{
    private static StoryDto ToDto(StoryItem s) => new(s.Id, s.Title, s.DateLabel, s.Body, s.SortOrder);

    [HttpGet]
    public async Task<IReadOnlyList<StoryDto>> List(int invitationId, CancellationToken ct) =>
        await Db.Story.AsNoTracking().Where(s => s.InvitationId == invitationId)
            .OrderBy(s => s.SortOrder).ThenBy(s => s.Id)
            .Select(s => new StoryDto(s.Id, s.Title, s.DateLabel, s.Body, s.SortOrder)).ToListAsync(ct);

    [HttpPost]
    public async Task<ActionResult<StoryDto>> Create(int invitationId, [FromBody] StoryInput input, CancellationToken ct)
    {
        var s = new StoryItem { TenantId = TenantId, InvitationId = invitationId };
        Apply(input, s);
        Db.Story.Add(s);
        await Db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, ToDto(s));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<StoryDto>> Update(int invitationId, int id, [FromBody] StoryInput input, CancellationToken ct)
    {
        var s = await Db.Story.FirstOrDefaultAsync(x => x.Id == id && x.InvitationId == invitationId, ct);
        if (s is null) return NotFound();
        Apply(input, s);
        await Db.SaveChangesAsync(ct);
        return ToDto(s);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int invitationId, int id, CancellationToken ct) =>
        await Db.Story.Where(s => s.Id == id && s.InvitationId == invitationId).ExecuteDeleteAsync(ct) == 0
            ? NotFound() : NoContent();

    private static void Apply(StoryInput i, StoryItem s)
    {
        s.Title = i.Title.Trim(); s.DateLabel = i.DateLabel.Trim(); s.Body = i.Body.Trim(); s.SortOrder = i.SortOrder;
    }
}

[Route("api/app/invitations/{invitationId:int}/gifts")]
public class AppGiftsController(AppDbContext db, TenantScope scope) : InvitationControllerBase(db, scope)
{
    private static GiftDto ToDto(GiftAccount g) => new(g.Id, g.Bank, g.AccountNumber, g.AccountHolder, g.SortOrder);

    [HttpGet]
    public async Task<IReadOnlyList<GiftDto>> List(int invitationId, CancellationToken ct) =>
        await Db.Gifts.AsNoTracking().Where(g => g.InvitationId == invitationId)
            .OrderBy(g => g.SortOrder).ThenBy(g => g.Id)
            .Select(g => new GiftDto(g.Id, g.Bank, g.AccountNumber, g.AccountHolder, g.SortOrder)).ToListAsync(ct);

    [HttpPost]
    public async Task<ActionResult<GiftDto>> Create(int invitationId, [FromBody] GiftInput input, CancellationToken ct)
    {
        var g = new GiftAccount { TenantId = TenantId, InvitationId = invitationId };
        Apply(input, g);
        Db.Gifts.Add(g);
        await Db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, ToDto(g));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<GiftDto>> Update(int invitationId, int id, [FromBody] GiftInput input, CancellationToken ct)
    {
        var g = await Db.Gifts.FirstOrDefaultAsync(x => x.Id == id && x.InvitationId == invitationId, ct);
        if (g is null) return NotFound();
        Apply(input, g);
        await Db.SaveChangesAsync(ct);
        return ToDto(g);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int invitationId, int id, CancellationToken ct) =>
        await Db.Gifts.Where(g => g.Id == id && g.InvitationId == invitationId).ExecuteDeleteAsync(ct) == 0
            ? NotFound() : NoContent();

    private static void Apply(GiftInput i, GiftAccount g)
    {
        g.Bank = i.Bank.Trim(); g.AccountNumber = i.AccountNumber.Trim();
        g.AccountHolder = i.AccountHolder.Trim(); g.SortOrder = i.SortOrder;
    }
}
