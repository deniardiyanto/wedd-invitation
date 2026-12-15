using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Dtos;
using WeddingApi.Models;
using WeddingApi.Services;

namespace WeddingApi.Controllers;

[ApiController, Authorize(Policy = "Admin")]
[Route("api/admin/settings")]
public class AdminSettingsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<SettingsDto>> Get(CancellationToken ct)
    {
        var s = await db.Settings.AsNoTracking().FirstOrDefaultAsync(ct);
        return s is null ? NotFound(new ProblemDetails { Title = "Pengaturan belum dibuat." }) : SettingsDto.From(s);
    }

    /// <summary>Membuat bila belum ada, memperbarui bila sudah ada.</summary>
    [HttpPut]
    public async Task<ActionResult<SettingsDto>> Put([FromBody] SettingsDto dto, CancellationToken ct)
    {
        var s = await db.Settings.FirstOrDefaultAsync(ct);
        if (s is null) { s = new WeddingSettings(); db.Settings.Add(s); }
        dto.ApplyTo(s);
        await db.SaveChangesAsync(ct);
        return SettingsDto.From(s);
    }
}

[ApiController, Authorize(Policy = "Admin")]
[Route("api/admin/events")]
public class AdminEventsController(AppDbContext db) : ControllerBase
{
    private Task<int> OffsetAsync(CancellationToken ct) =>
        db.Settings.Select(s => (int?)s.UtcOffsetMinutes).FirstOrDefaultAsync(ct).ContinueWith(t => t.Result ?? 420, ct);

    [HttpGet]
    public async Task<IReadOnlyList<EventDto>> List(CancellationToken ct)
    {
        var offset = await OffsetAsync(ct);
        var all = await db.Events.AsNoTracking().ToListAsync(ct);
        return all.OrderBy(e => e.SortOrder).ThenBy(e => e.EventDate).ThenBy(e => e.StartTime)
            .Select(e => EventMapper.ToDto(e, offset)).ToList();
    }

    [HttpPost]
    public async Task<ActionResult<EventDto>> Create([FromBody] EventInput input, CancellationToken ct)
    {
        var e = new WeddingEvent();
        if (!TryApply(input, e)) return ValidationProblem(ModelState);
        db.Events.Add(e);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(List), EventMapper.ToDto(e, await OffsetAsync(ct)));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<EventDto>> Update(int id, [FromBody] EventInput input, CancellationToken ct)
    {
        var e = await db.Events.FindAsync([id], ct);
        if (e is null) return NotFound();
        if (!TryApply(input, e)) return ValidationProblem(ModelState);
        await db.SaveChangesAsync(ct);
        return EventMapper.ToDto(e, await OffsetAsync(ct));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var n = await db.Events.Where(e => e.Id == id).ExecuteDeleteAsync(ct);
        return n == 0 ? NotFound() : NoContent();
    }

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

[ApiController, Authorize(Policy = "Admin")]
[Route("api/admin/story")]
public class AdminStoryController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<StoryDto>> List(CancellationToken ct) =>
        await db.Story.AsNoTracking().OrderBy(s => s.SortOrder).ThenBy(s => s.Id)
            .Select(s => new StoryDto(s.Id, s.Title, s.DateLabel, s.Body, s.SortOrder)).ToListAsync(ct);

    [HttpPost]
    public async Task<ActionResult<StoryDto>> Create([FromBody] StoryInput input, CancellationToken ct)
    {
        var s = new StoryItem();
        Apply(input, s);
        db.Story.Add(s);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(List), new StoryDto(s.Id, s.Title, s.DateLabel, s.Body, s.SortOrder));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<StoryDto>> Update(int id, [FromBody] StoryInput input, CancellationToken ct)
    {
        var s = await db.Story.FindAsync([id], ct);
        if (s is null) return NotFound();
        Apply(input, s);
        await db.SaveChangesAsync(ct);
        return new StoryDto(s.Id, s.Title, s.DateLabel, s.Body, s.SortOrder);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        await db.Story.Where(s => s.Id == id).ExecuteDeleteAsync(ct) == 0 ? NotFound() : NoContent();

    private static void Apply(StoryInput i, StoryItem s)
    {
        s.Title = i.Title.Trim(); s.DateLabel = i.DateLabel.Trim(); s.Body = i.Body.Trim(); s.SortOrder = i.SortOrder;
    }
}

[ApiController, Authorize(Policy = "Admin")]
[Route("api/admin/gifts")]
public class AdminGiftsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<GiftDto>> List(CancellationToken ct) =>
        await db.Gifts.AsNoTracking().OrderBy(g => g.SortOrder).ThenBy(g => g.Id)
            .Select(g => new GiftDto(g.Id, g.Bank, g.AccountNumber, g.AccountHolder, g.SortOrder)).ToListAsync(ct);

    [HttpPost]
    public async Task<ActionResult<GiftDto>> Create([FromBody] GiftInput input, CancellationToken ct)
    {
        var g = new GiftAccount();
        Apply(input, g);
        db.Gifts.Add(g);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(List), new GiftDto(g.Id, g.Bank, g.AccountNumber, g.AccountHolder, g.SortOrder));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<GiftDto>> Update(int id, [FromBody] GiftInput input, CancellationToken ct)
    {
        var g = await db.Gifts.FindAsync([id], ct);
        if (g is null) return NotFound();
        Apply(input, g);
        await db.SaveChangesAsync(ct);
        return new GiftDto(g.Id, g.Bank, g.AccountNumber, g.AccountHolder, g.SortOrder);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        await db.Gifts.Where(g => g.Id == id).ExecuteDeleteAsync(ct) == 0 ? NotFound() : NoContent();

    private static void Apply(GiftInput i, GiftAccount g)
    {
        g.Bank = i.Bank.Trim(); g.AccountNumber = i.AccountNumber.Trim();
        g.AccountHolder = i.AccountHolder.Trim(); g.SortOrder = i.SortOrder;
    }
}
