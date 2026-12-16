using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Dtos;
using WeddingApi.Models;

namespace WeddingApi.Services;

public class CatalogEmptyException() : Exception("Katalog template/tema belum tersedia. Hubungi pengelola platform.");

/// <summary>
/// Menyusun desain undangan, snapshot isi, dan menerbitkannya. Selalu dipanggil di dalam scope tenant
/// (query filter berlaku) kecuali oleh seed/platform yang memakai Bypass.
/// </summary>
public class DesignService(AppDbContext db)
{
    private const int KeepPublications = 20;

    // ---------- Desain draft ----------

    /// <summary>Desain draft undangan; dibuat dengan template/tema bawaan bila belum ada.</summary>
    public async Task<InvitationDesign> EnsureDesignAsync(int invitationId, int tenantId, CancellationToken ct)
    {
        var d = await db.Designs.Include(x => x.TemplateVersion!).ThenInclude(v => v.Template)
            .Include(x => x.Theme).FirstOrDefaultAsync(x => x.InvitationId == invitationId, ct);
        if (d is not null) return d;

        var template = await db.Templates.Where(t => t.Status == CatalogStatus.Active)
            .OrderBy(t => t.SortOrder).ThenBy(t => t.Id)
            .Where(t => t.Versions.Any(v => v.Status == TemplateVersionStatus.Published))
            .FirstOrDefaultAsync(ct) ?? throw new CatalogEmptyException();
        var version = await LatestVersionAsync(template.Id, ct) ?? throw new CatalogEmptyException();
        var theme = await db.Themes.FirstOrDefaultAsync(t => t.Key == template.DefaultThemeKey && t.Status == CatalogStatus.Active, ct)
            ?? await db.Themes.Where(t => t.Status == CatalogStatus.Active).OrderBy(t => t.SortOrder).FirstOrDefaultAsync(ct)
            ?? throw new CatalogEmptyException();

        d = new InvitationDesign
        {
            InvitationId = invitationId, TenantId = tenantId,
            TemplateVersionId = version.Id, ThemeId = theme.Id,
            OverridesJson = "{}", SectionsJson = "[]"
        };
        db.Designs.Add(d);
        await db.SaveChangesAsync(ct);
        d.TemplateVersion = version; version.Template = template; d.Theme = theme;
        return d;
    }

    public Task<TemplateVersion?> LatestVersionAsync(int templateId, CancellationToken ct) =>
        db.TemplateVersions.Include(v => v.Template)
            .Where(v => v.TemplateId == templateId && v.Status == TemplateVersionStatus.Published)
            .OrderByDescending(v => v.Number).FirstOrDefaultAsync(ct);

    public async Task<DesignDto> ToDtoAsync(InvitationDesign d, CancellationToken ct)
    {
        var v = d.TemplateVersion!; var t = v.Template!;
        var latest = await LatestVersionAsync(t.Id, ct);
        var def = DesignRules.ParseDefinition(v.DefinitionJson);
        var saved = JsonSerializer.Deserialize<List<SectionConfig>>(d.SectionsJson, DesignRules.Json) ?? [];
        var overrides = JsonSerializer.Deserialize<DesignOverrides>(d.OverridesJson, DesignRules.Json) ?? new();
        var sections = DesignRules.ResolveSections(def, saved)
            .Select(x => new SectionConfigDto(x.Def.Type, x.Def.Variant, x.Def.Required, x.Config.Enabled, x.Config.Title, x.Config.Options))
            .ToList();
        var lv = latest ?? v;
        return new DesignDto(
            t.Id, t.Key, t.Name, v.Id, v.Number, lv.Id, lv.Number, latest is not null && latest.Number > v.Number,
            d.Theme!.Key, overrides.Colors, sections, t.Status == CatalogStatus.Archived);
    }

    public static PublishedDesignDto ToPublishedDesign(InvitationDesign d)
    {
        var v = d.TemplateVersion!; var t = v.Template!;
        var def = DesignRules.ParseDefinition(v.DefinitionJson);
        var saved = JsonSerializer.Deserialize<List<SectionConfig>>(d.SectionsJson, DesignRules.Json) ?? [];
        var overrides = JsonSerializer.Deserialize<DesignOverrides>(d.OverridesJson, DesignRules.Json) ?? new();
        var tokens = DesignRules.Merge(DesignRules.ParseTokens(d.Theme!.TokensJson), overrides);
        var sections = DesignRules.ResolveSections(def, saved)
            .Where(x => x.Config.Enabled)
            .Select(x => new PublishedSectionDto(x.Def.Type, x.Def.Variant, x.Config.Title, x.Config.Options))
            .ToList();
        return new PublishedDesignDto(
            new PublishedTemplateDto(t.Key, t.Name, v.Number),
            new PublishedThemeDto(d.Theme.Key, d.Theme.Name, tokens), sections);
    }

    // ---------- Snapshot isi ----------

    /// <summary>Isi undangan saat ini (draft) dalam bentuk yang sama dengan yang dilihat publik.</summary>
    public async Task<InvitationSnapshot> BuildSnapshotAsync(int invitationId, int tenantId, CancellationToken ct)
    {
        var settings = await db.Settings.AsNoTracking().FirstOrDefaultAsync(s => s.InvitationId == invitationId, ct)
            ?? SettingsDefaults.Create(invitationId, tenantId);

        var events = (await db.Events.AsNoTracking().Where(e => e.InvitationId == invitationId).ToListAsync(ct))
            .OrderBy(e => e.EventDate).ThenBy(e => e.StartTime)
            .Select(e => EventMapper.ToDto(e, settings.UtcOffsetMinutes)).ToList();
        var story = await db.Story.AsNoTracking().Where(s => s.InvitationId == invitationId)
            .OrderBy(s => s.SortOrder).ThenBy(s => s.Id)
            .Select(s => new StoryDto(s.Id, s.Title, s.DateLabel, s.Body, s.SortOrder)).ToListAsync(ct);
        var photos = await db.Photos.AsNoTracking().Where(p => p.InvitationId == invitationId)
            .OrderBy(p => p.SortOrder).ThenBy(p => p.Id)
            .Select(p => new PhotoDto(p.Id, p.Url, p.Caption, p.SortOrder)).ToListAsync(ct);
        var gifts = await db.Gifts.AsNoTracking().Where(x => x.InvitationId == invitationId)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
            .Select(x => new GiftDto(x.Id, x.Bank, x.AccountNumber, x.AccountHolder, x.SortOrder)).ToListAsync(ct);

        var design = await EnsureDesignAsync(invitationId, tenantId, ct);
        return new InvitationSnapshot(SettingsDto.From(settings), events, story, photos, gifts, ToPublishedDesign(design));
    }

    public static string Hash(string json) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));

    // ---------- Terbit ----------

    public async Task<InvitationPublication> PublishAsync(Invitation inv, int? userId, CancellationToken ct)
    {
        var snap = await BuildSnapshotAsync(inv.Id, inv.TenantId, ct);
        var json = JsonSerializer.Serialize(snap, DesignRules.Json);
        var design = await EnsureDesignAsync(inv.Id, inv.TenantId, ct);

        var last = await db.Publications.Where(p => p.InvitationId == inv.Id).MaxAsync(p => (int?)p.Number, ct) ?? 0;
        var pub = new InvitationPublication
        {
            InvitationId = inv.Id, TenantId = inv.TenantId, Number = last + 1,
            SnapshotJson = json, ContentHash = Hash(json),
            TemplateVersionId = design.TemplateVersionId,
            TemplateVersionNumber = design.TemplateVersion!.Number,
            TemplateKey = design.TemplateVersion.Template!.Key,
            ThemeKey = design.Theme!.Key,
            PublishedByUserId = userId
        };
        db.Publications.Add(pub);
        inv.PublishedAt ??= DateTime.UtcNow;

        var old = await db.Publications.Where(p => p.InvitationId == inv.Id && p.Number <= last - KeepPublications + 1)
            .ToListAsync(ct);
        db.Publications.RemoveRange(old);
        return pub;
    }

    /// <summary>Nomor terbit aktif dan apakah draft berbeda dari yang tayang.</summary>
    public async Task<(int? Number, bool Unpublished)> StatusAsync(Invitation inv, CancellationToken ct)
    {
        var latest = await db.Publications.AsNoTracking().Where(p => p.InvitationId == inv.Id)
            .OrderByDescending(p => p.Number).Select(p => new { p.Number, p.ContentHash }).FirstOrDefaultAsync(ct);
        if (latest is null) return (null, false);
        var snap = await BuildSnapshotAsync(inv.Id, inv.TenantId, ct);
        var hash = Hash(JsonSerializer.Serialize(snap, DesignRules.Json));
        return (latest.Number, hash != latest.ContentHash);
    }
}
