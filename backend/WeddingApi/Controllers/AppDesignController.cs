using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Dtos;
using WeddingApi.Models;
using WeddingApi.Services;

namespace WeddingApi.Controllers;

/// <summary>Pilihan tampilan (template, tema, pengaturan bagian) dan pratinjau untuk satu undangan milik tenant.</summary>
[Route("api/app/invitations/{invitationId:int}")]
public class AppDesignController(AppDbContext db, TenantScope scope, AuditService audit, DesignService design, PlanService plans)
    : InvitationControllerBase(db, scope)
{
    private ActionResult Problems(IEnumerable<string> errors, string field)
    {
        foreach (var e in errors) ModelState.AddModelError(field, e);
        return ValidationProblem(ModelState);
    }

    [HttpGet("design")]
    public async Task<ActionResult<DesignDto>> Get(int invitationId, CancellationToken ct)
    {
        try { return await design.ToDtoAsync(await design.EnsureDesignAsync(invitationId, TenantId, ct), ct); }
        catch (CatalogEmptyException e) { return Fail(409, e.Message); }
    }

    [HttpPut("design")]
    public async Task<ActionResult<DesignDto>> Put(int invitationId, [FromBody] DesignInput input, CancellationToken ct)
    {
        InvitationDesign d;
        try { d = await design.EnsureDesignAsync(invitationId, TenantId, ct); }
        catch (CatalogEmptyException e) { return Fail(409, e.Message); }

        // Versi template: boleh tetap, atau pindah ke versi aktif milik template aktif (mengganti template / memperbarui versi).
        var version = d.TemplateVersion!;
        if (input.TemplateVersionId is int vid && vid != d.TemplateVersionId)
        {
            var target = await Db.TemplateVersions.Include(v => v.Template).FirstOrDefaultAsync(v => v.Id == vid, ct);
            if (target is null || target.Status != TemplateVersionStatus.Published || target.Template!.Status != CatalogStatus.Active)
                return Problems(["Template/versi tidak tersedia."], "templateVersionId");
            version = target;
        }

        var themeKey = input.ThemeKey.Trim();
        var theme = d.Theme!;
        if (themeKey != theme.Key)
        {
            var t = await Db.Themes.FirstOrDefaultAsync(x => x.Key == themeKey && x.Status == CatalogStatus.Active, ct);
            if (t is null) return Problems(["Tema tidak tersedia."], "themeKey");
            theme = t;
        }

        // Memilih template/tema premium BARU butuh paket yang mengizinkan. Pilihan lama dibiarkan (tidak memaksa turun desain saat paket berakhir).
        var newTemplatePremium = version.Template!.IsPremium && version.Id != d.TemplateVersionId;
        var newThemePremium = theme.IsPremium && theme.Id != d.ThemeId;
        if (await plans.CheckPremiumChoiceAsync(TenantId, newTemplatePremium, newThemePremium, ct) is { } premium) return PlanLimit(premium);

        var overrides = new DesignOverrides { Colors = input.ColorOverrides ?? [] };
        var errors = DesignRules.ValidateOverrides(overrides);
        var def = DesignRules.ParseDefinition(version.DefinitionJson);
        var sections = input.Sections.Select(x => new SectionConfig
        {
            Type = x.Type, Enabled = x.Enabled, Title = string.IsNullOrWhiteSpace(x.Title) ? null : x.Title.Trim(),
            Options = x.Options ?? []
        }).ToList();
        errors.AddRange(DesignRules.ValidateSections(def, sections));
        if (errors.Count > 0) return Problems(errors, "design");

        d.TemplateVersionId = version.Id; d.TemplateVersion = version;
        d.ThemeId = theme.Id; d.Theme = theme;
        d.OverridesJson = JsonSerializer.Serialize(overrides, DesignRules.Json);
        d.SectionsJson = JsonSerializer.Serialize(sections, DesignRules.Json);
        d.UpdatedAt = DateTime.UtcNow;
        audit.Log("design.update", nameof(InvitationDesign), invitationId, $"{version.Template!.Key} v{version.Number} / {theme.Key}");
        await Db.SaveChangesAsync(ct);
        return await design.ToDtoAsync(d, ct);
    }

    /// <summary>Pratinjau DRAFT: bentuk sama dengan halaman publik, tanpa data tamu.</summary>
    [HttpGet("preview")]
    public async Task<ActionResult<InvitationDto>> Preview(int invitationId, CancellationToken ct)
    {
        try
        {
            var s = await design.BuildSnapshotAsync(invitationId, TenantId, ct);
            return new InvitationDto(s.Settings, s.Events, s.Story, s.Photos, s.Gifts, null, s.Design);
        }
        catch (CatalogEmptyException e) { return Fail(409, e.Message); }
    }

    [HttpGet("publications")]
    public async Task<IReadOnlyList<PublicationDto>> Publications(int invitationId, CancellationToken ct) =>
        await Db.Publications.AsNoTracking().Where(p => p.InvitationId == invitationId)
            .OrderByDescending(p => p.Number)
            .Select(p => new PublicationDto(p.Number, p.PublishedAt, p.TemplateKey, p.TemplateVersionNumber, p.ThemeKey))
            .ToListAsync(ct);
}
