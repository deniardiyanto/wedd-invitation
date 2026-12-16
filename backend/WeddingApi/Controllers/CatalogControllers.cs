using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Dtos;
using WeddingApi.Models;
using WeddingApi.Services;

namespace WeddingApi.Controllers;

/// <summary>Katalog publik: template aktif (versi terbaru) dan tema aktif. Tidak berisi data customer; dipakai pratinjau dan pemilih desain.</summary>
[ApiController]
[Route("api/public/catalog")]
[ServiceFilter(typeof(BypassScopeFilter))]
public class PublicCatalogController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<CatalogDto> Get(CancellationToken ct)
    {
        var templates = await db.Templates.AsNoTracking().Include(t => t.Versions)
            .Where(t => t.Status == CatalogStatus.Active).OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToListAsync(ct);
        var list = new List<CatalogTemplateDto>();
        foreach (var t in templates)
        {
            var v = t.Versions.Where(x => x.Status == TemplateVersionStatus.Published).OrderByDescending(x => x.Number).FirstOrDefault();
            if (v is null) continue;
            list.Add(new CatalogTemplateDto(t.Id, t.Key, t.Name, t.Description, t.IsPremium, t.DefaultThemeKey,
                v.Id, v.Number, DesignRules.ParseDefinition(v.DefinitionJson).Sections));
        }
        var themes = (await db.Themes.AsNoTracking().Where(t => t.Status == CatalogStatus.Active)
                .OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToListAsync(ct))
            .Select(t => new CatalogThemeDto(t.Id, t.Key, t.Name, t.Description, t.IsPremium, DesignRules.ParseTokens(t.TokensJson)))
            .ToList();
        return new CatalogDto(list, themes);
    }
}

/// <summary>Pengelolaan katalog oleh Super Admin. Versi template tidak bisa diedit: perubahan = versi baru, undangan lama tidak tersentuh.</summary>
[Route("api/platform")]
public class PlatformCatalogController(AppDbContext db, AuditService audit) : PlatformControllerBase(db)
{
    private ActionResult Problems(IEnumerable<string> errors, string field)
    {
        foreach (var e in errors) ModelState.AddModelError(field, e);
        return ValidationProblem(ModelState);
    }

    private ActionResult Fail(int status, string title) =>
        new ObjectResult(new ProblemDetails { Status = status, Title = title }) { StatusCode = status };

    // ---------- Template ----------

    private async Task<TemplateAdminDto> ToDto(Template t, CancellationToken ct)
    {
        var usage = await Db.Designs.IgnoreQueryFilters().Where(d => d.TemplateVersion!.TemplateId == t.Id)
            .GroupBy(d => d.TemplateVersionId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
        var versions = t.Versions.OrderByDescending(v => v.Number)
            .Select(v => new TemplateVersionAdminDto(v.Id, v.Number, v.Status, v.ChangeNotes, v.CreatedAt,
                DesignRules.ParseDefinition(v.DefinitionJson).Sections, usage.GetValueOrDefault(v.Id))).ToList();
        return new TemplateAdminDto(t.Id, t.Key, t.Name, t.Description, t.Status, t.IsPremium, t.SortOrder, t.DefaultThemeKey, versions);
    }

    [HttpGet("templates")]
    public async Task<IReadOnlyList<TemplateAdminDto>> Templates(CancellationToken ct)
    {
        var all = await Db.Templates.Include(t => t.Versions).OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToListAsync(ct);
        var result = new List<TemplateAdminDto>();
        foreach (var t in all) result.Add(await ToDto(t, ct));
        return result;
    }

    [HttpPost("templates")]
    public async Task<ActionResult<TemplateAdminDto>> CreateTemplate([FromBody] TemplateInput input, CancellationToken ct)
    {
        var key = input.Key.Trim().ToLowerInvariant();
        if (!DesignRules.IsValidKey(key)) return Problems(["Kunci hanya huruf kecil, angka, dan strip (2–40 karakter)."], "key");
        if (await Db.Templates.AnyAsync(t => t.Key == key, ct)) return Problems(["Kunci template sudah dipakai."], "key");
        if (!await Db.Themes.AnyAsync(t => t.Key == input.DefaultThemeKey, ct)) return Problems(["Tema bawaan tidak ditemukan."], "defaultThemeKey");

        var def = new TemplateDefinition(input.Sections ?? []);
        var errors = DesignRules.ValidateDefinition(def);
        if (errors.Count > 0) return Problems(errors, "sections");

        var t = new Template
        {
            Key = key, Name = input.Name.Trim(), Description = input.Description.Trim(), IsPremium = input.IsPremium,
            SortOrder = input.SortOrder, DefaultThemeKey = input.DefaultThemeKey, Status = input.Status,
            Versions = [new TemplateVersion { Number = 1, ChangeNotes = "Versi awal.", DefinitionJson = System.Text.Json.JsonSerializer.Serialize(def, DesignRules.Json) }]
        };
        Db.Templates.Add(t);
        audit.Log("template.create", nameof(Template), key);
        await Db.SaveChangesAsync(ct);
        return StatusCode(201, await ToDto(t, ct));
    }

    /// <summary>Ubah metadata dan status. Kunci tidak berubah. Mengarsipkan template tidak memengaruhi undangan yang sudah memakainya.</summary>
    [HttpPut("templates/{id:int}")]
    public async Task<ActionResult<TemplateAdminDto>> UpdateTemplate(int id, [FromBody] TemplateInput input, CancellationToken ct)
    {
        var t = await Db.Templates.Include(x => x.Versions).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (t is null) return Fail(404, "Template tidak ditemukan.");
        if (!await Db.Themes.AnyAsync(x => x.Key == input.DefaultThemeKey, ct)) return Problems(["Tema bawaan tidak ditemukan."], "defaultThemeKey");

        t.Name = input.Name.Trim(); t.Description = input.Description.Trim(); t.IsPremium = input.IsPremium;
        t.SortOrder = input.SortOrder; t.DefaultThemeKey = input.DefaultThemeKey; t.UpdatedAt = DateTime.UtcNow;
        if (t.Status != input.Status) audit.Log("template.status", nameof(Template), t.Key, $"{t.Status} -> {input.Status}");
        t.Status = input.Status;
        audit.Log("template.update", nameof(Template), t.Key);
        await Db.SaveChangesAsync(ct);
        return await ToDto(t, ct);
    }

    /// <summary>Versi baru (nomor berikutnya). Versi sebelumnya tidak diubah sehingga undangan yang memakainya tetap sama.</summary>
    [HttpPost("templates/{id:int}/versions")]
    public async Task<ActionResult<TemplateAdminDto>> AddVersion(int id, [FromBody] TemplateVersionInput input, CancellationToken ct)
    {
        var t = await Db.Templates.Include(x => x.Versions).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (t is null) return Fail(404, "Template tidak ditemukan.");

        var def = new TemplateDefinition(input.Sections);
        var errors = DesignRules.ValidateDefinition(def);
        if (errors.Count > 0) return Problems(errors, "sections");

        var next = t.Versions.Max(v => v.Number) + 1;
        t.Versions.Add(new TemplateVersion
        {
            Number = next, ChangeNotes = input.ChangeNotes?.Trim(),
            DefinitionJson = System.Text.Json.JsonSerializer.Serialize(def, DesignRules.Json)
        });
        t.UpdatedAt = DateTime.UtcNow;
        audit.Log("template.version", nameof(Template), t.Key, $"v{next}");
        await Db.SaveChangesAsync(ct);
        return StatusCode(201, await ToDto(t, ct));
    }

    [HttpPatch("templates/{id:int}/versions/{versionId:int}/status")]
    public async Task<IActionResult> SetVersionStatus(int id, int versionId, [FromBody] TemplateVersionStatusInput input, CancellationToken ct)
    {
        var v = await Db.TemplateVersions.Include(x => x.Template).FirstOrDefaultAsync(x => x.Id == versionId && x.TemplateId == id, ct);
        if (v is null) return Fail(404, "Versi tidak ditemukan.");
        var target = input.Status!.Value;
        if (target == TemplateVersionStatus.Retired &&
            !await Db.TemplateVersions.AnyAsync(x => x.TemplateId == id && x.Id != versionId && x.Status == TemplateVersionStatus.Published, ct))
            return Fail(409, "Tidak bisa menarik satu-satunya versi aktif. Buat versi baru dulu atau arsipkan template.");
        audit.Log("template.version_status", nameof(Template), v.Template!.Key, $"v{v.Number}: {v.Status} -> {target}");
        v.Status = target;
        await Db.SaveChangesAsync(ct);
        return NoContent();
    }

    // ---------- Tema ----------

    private ThemeAdminDto ToDto(Theme t, int inUse) =>
        new(t.Id, t.Key, t.Name, t.Description, t.Status, t.IsPremium, t.SortOrder, DesignRules.ParseTokens(t.TokensJson), inUse);

    [HttpGet("themes")]
    public async Task<IReadOnlyList<ThemeAdminDto>> Themes(CancellationToken ct)
    {
        var usage = await Db.Designs.IgnoreQueryFilters().GroupBy(d => d.ThemeId)
            .Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
        return (await Db.Themes.OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToListAsync(ct))
            .Select(t => ToDto(t, usage.GetValueOrDefault(t.Id))).ToList();
    }

    [HttpPost("themes")]
    public async Task<ActionResult<ThemeAdminDto>> CreateTheme([FromBody] ThemeInput input, CancellationToken ct)
    {
        var key = input.Key.Trim().ToLowerInvariant();
        if (!DesignRules.IsValidKey(key)) return Problems(["Kunci hanya huruf kecil, angka, dan strip (2–40 karakter)."], "key");
        if (await Db.Themes.AnyAsync(t => t.Key == key, ct)) return Problems(["Kunci tema sudah dipakai."], "key");
        var errors = DesignRules.ValidateTokens(input.Tokens);
        if (errors.Count > 0) return Problems(errors, "tokens");

        var t = new Theme
        {
            Key = key, Name = input.Name.Trim(), Description = input.Description.Trim(), IsPremium = input.IsPremium,
            SortOrder = input.SortOrder, Status = input.Status,
            TokensJson = System.Text.Json.JsonSerializer.Serialize(input.Tokens, DesignRules.Json)
        };
        Db.Themes.Add(t);
        audit.Log("theme.create", nameof(Theme), key);
        await Db.SaveChangesAsync(ct);
        return StatusCode(201, ToDto(t, 0));
    }

    /// <summary>
    /// Mengubah tema memengaruhi DRAFT undangan yang memakainya, tetapi TIDAK undangan yang sudah terbit
    /// (halaman publik membaca snapshot; perubahan baru tampil saat customer menerbitkan ulang).
    /// </summary>
    [HttpPut("themes/{id:int}")]
    public async Task<ActionResult<ThemeAdminDto>> UpdateTheme(int id, [FromBody] ThemeInput input, CancellationToken ct)
    {
        var t = await Db.Themes.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (t is null) return Fail(404, "Tema tidak ditemukan.");
        var errors = DesignRules.ValidateTokens(input.Tokens);
        if (errors.Count > 0) return Problems(errors, "tokens");

        t.Name = input.Name.Trim(); t.Description = input.Description.Trim(); t.IsPremium = input.IsPremium;
        t.SortOrder = input.SortOrder; t.UpdatedAt = DateTime.UtcNow;
        if (t.Status != input.Status) audit.Log("theme.status", nameof(Theme), t.Key, $"{t.Status} -> {input.Status}");
        t.Status = input.Status;
        t.TokensJson = System.Text.Json.JsonSerializer.Serialize(input.Tokens, DesignRules.Json);
        audit.Log("theme.update", nameof(Theme), t.Key);
        await Db.SaveChangesAsync(ct);
        var inUse = await Db.Designs.IgnoreQueryFilters().CountAsync(d => d.ThemeId == id, ct);
        return ToDto(t, inUse);
    }
}
