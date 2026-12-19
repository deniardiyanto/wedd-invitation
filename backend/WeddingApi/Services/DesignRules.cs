using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace WeddingApi.Services;

// ---------- Bentuk data desain (disimpan sebagai JSON) ----------

public record SectionDef(string Type, string Variant, bool Required, bool DefaultEnabled);
public record TemplateDefinition(List<SectionDef> Sections);

public record ThemeColors(
    string Ivory, string Paper, string Soft, string Ink, string Muted, string Accent, string AccentDeep, string Ornament);
public record ThemeFonts(string Heading, string Script, string Body);
/// <summary>Motion = animasi muncul saat scroll; CoverEffect = efek buka cover; Surface = gaya kartu/tombol (soft|flat|brutal). Null = bawaan.</summary>
public record ThemeTokens(ThemeColors Colors, ThemeFonts Fonts, int Radius, string ButtonShape, string Ornament,
    string? Motion = null, string? CoverEffect = null, string? Surface = null);

public class SectionConfig
{
    public string Type { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public string? Title { get; set; }
    public Dictionary<string, bool> Options { get; set; } = [];
}

public class DesignOverrides
{
    public Dictionary<string, string> Colors { get; set; } = [];
}

/// <summary>
/// Satu-satunya tempat yang menentukan apa yang boleh ada di template/tema. Semua nilai berasal dari daftar putih
/// (jenis bagian, varian, kunci font, enum, warna hex) sehingga data katalog tidak pernah berisi CSS, HTML, atau kode.
/// </summary>
public static class DesignRules
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Urutan bagian yang mungkin dipakai + varian yang didukung frontend.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> SectionVariants = new Dictionary<string, string[]>
    {
        ["hero"] = ["overlay", "split", "minimal", "framed", "poster"],
        ["quote"] = ["centered", "pull"],
        ["couple"] = ["cards", "inline", "polaroid"],
        ["story"] = ["timeline", "cards", "tracklist"],
        ["events"] = ["cards", "list", "ticket"],
        ["gallery"] = ["masonry", "grid", "collage"],
        ["gift"] = ["cards"],
        ["rsvp"] = ["card"],
        ["closing"] = ["photo", "plain", "poster"],
    };

    /// <summary>Opsi per bagian yang boleh diatur customer (semua boolean).</summary>
    public static readonly IReadOnlyDictionary<string, string[]> SectionOptions = new Dictionary<string, string[]>
    {
        ["events"] = ["showMap", "showCountdown"],
        ["rsvp"] = ["showWishes"],
    };

    public static readonly string[] ColorKeys = ["ivory", "paper", "soft", "ink", "muted", "accent", "accentDeep", "ornament"];
    public static readonly string[] HeadingFonts = ["cormorant", "playfair", "lora", "baskerville", "inter", "cinzel", "anton"];
    public static readonly string[] ScriptFonts = ["pinyon", "greatvibes", "dancing", "none"];
    public static readonly string[] BodyFonts = ["jost", "inter", "montserrat", "lora", "spacemono"];
    public static readonly string[] ButtonShapes = ["pill", "rounded", "square"];
    public static readonly string[] Ornaments = ["floral", "line", "dots", "gunungan", "burst", "none"];
    public static readonly string[] Motions = ["none", "fade", "rise", "zoom", "blur", "stamp"];
    public static readonly string[] CoverEffects = ["slide", "fade", "split", "wipe"];
    public static readonly string[] Surfaces = ["soft", "flat", "brutal"];

    private static readonly Regex Hex = new("^#[0-9a-fA-F]{6}$", RegexOptions.Compiled);
    private static readonly Regex KeyRx = new("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.Compiled);

    public static bool IsValidKey(string? key) => key is { Length: >= 2 and <= 40 } && KeyRx.IsMatch(key);

    // ---------- Template ----------

    public static List<string> ValidateDefinition(TemplateDefinition? def)
    {
        var errors = new List<string>();
        if (def?.Sections is null || def.Sections.Count == 0) return ["Template harus punya minimal satu bagian."];
        if (def.Sections.Count > SectionVariants.Count) errors.Add("Terlalu banyak bagian.");

        var seen = new HashSet<string>();
        foreach (var s in def.Sections)
        {
            if (!SectionVariants.TryGetValue(s.Type ?? "", out var variants)) { errors.Add($"Jenis bagian '{s.Type}' tidak dikenal."); continue; }
            if (!seen.Add(s.Type!)) errors.Add($"Bagian '{s.Type}' dipakai lebih dari sekali.");
            if (!variants.Contains(s.Variant)) errors.Add($"Varian '{s.Variant}' tidak tersedia untuk bagian '{s.Type}'.");
            if (s.Required && !s.DefaultEnabled) errors.Add($"Bagian wajib '{s.Type}' harus aktif secara bawaan.");
        }
        if (!seen.Contains("hero")) errors.Add("Template wajib memuat bagian 'hero'.");
        else if (def.Sections[0].Type != "hero") errors.Add("Bagian 'hero' harus berada paling atas.");
        return errors;
    }

    public static TemplateDefinition ParseDefinition(string json) =>
        JsonSerializer.Deserialize<TemplateDefinition>(json, Json) ?? new TemplateDefinition([]);

    // ---------- Tema ----------

    public static List<string> ValidateTokens(ThemeTokens? t)
    {
        var errors = new List<string>();
        if (t?.Colors is null || t.Fonts is null) return ["Token tema tidak lengkap."];

        var c = ColorMap(t.Colors);
        foreach (var k in ColorKeys)
            if (!c.TryGetValue(k, out var v) || !IsHex(v)) errors.Add($"Warna '{k}' harus berformat #RRGGBB.");
        if (!HeadingFonts.Contains(t.Fonts.Heading)) errors.Add("Font judul tidak tersedia.");
        if (!ScriptFonts.Contains(t.Fonts.Script)) errors.Add("Font tulisan tangan tidak tersedia.");
        if (!BodyFonts.Contains(t.Fonts.Body)) errors.Add("Font isi tidak tersedia.");
        if (t.Radius is < 0 or > 32) errors.Add("Radius harus 0–32.");
        if (!ButtonShapes.Contains(t.ButtonShape)) errors.Add("Bentuk tombol tidak tersedia.");
        if (!Ornaments.Contains(t.Ornament)) errors.Add("Ornamen tidak tersedia.");
        if (t.Motion is not null && !Motions.Contains(t.Motion)) errors.Add("Gaya animasi tidak tersedia.");
        if (t.CoverEffect is not null && !CoverEffects.Contains(t.CoverEffect)) errors.Add("Efek cover tidak tersedia.");
        if (t.Surface is not null && !Surfaces.Contains(t.Surface)) errors.Add("Gaya permukaan tidak tersedia.");
        return errors;
    }

    public static ThemeTokens ParseTokens(string json) =>
        JsonSerializer.Deserialize<ThemeTokens>(json, Json)!;

    public static bool IsHex(string? v) => v is not null && Hex.IsMatch(v);

    private static Dictionary<string, string> ColorMap(ThemeColors c) => new()
    {
        ["ivory"] = c.Ivory, ["paper"] = c.Paper, ["soft"] = c.Soft, ["ink"] = c.Ink, ["muted"] = c.Muted,
        ["accent"] = c.Accent, ["accentDeep"] = c.AccentDeep, ["ornament"] = c.Ornament
    };

    /// <summary>Terapkan penimpaan warna customer di atas token tema.</summary>
    public static ThemeTokens Merge(ThemeTokens t, DesignOverrides? o)
    {
        if (o is null || o.Colors.Count == 0) return t;
        var m = ColorMap(t.Colors);
        foreach (var (k, v) in o.Colors) if (ColorKeys.Contains(k) && IsHex(v)) m[k] = v;
        return t with
        {
            Colors = new ThemeColors(m["ivory"], m["paper"], m["soft"], m["ink"], m["muted"], m["accent"], m["accentDeep"], m["ornament"])
        };
    }

    public static List<string> ValidateOverrides(DesignOverrides? o)
    {
        var errors = new List<string>();
        if (o is null) return errors;
        if (o.Colors.Count > ColorKeys.Length) errors.Add("Terlalu banyak penimpaan warna.");
        foreach (var (k, v) in o.Colors)
        {
            if (!ColorKeys.Contains(k)) errors.Add($"Warna '{k}' tidak dikenal.");
            else if (!IsHex(v)) errors.Add($"Warna '{k}' harus berformat #RRGGBB.");
        }
        return errors;
    }

    // ---------- Pengaturan bagian milik undangan ----------

    /// <summary>Gabungkan definisi template dengan pilihan customer: urutan & varian dari template, aktif/judul/opsi dari customer.</summary>
    public static List<(SectionDef Def, SectionConfig Config)> ResolveSections(TemplateDefinition def, IEnumerable<SectionConfig>? saved)
    {
        var byType = (saved ?? []).GroupBy(x => x.Type).ToDictionary(g => g.Key, g => g.First());
        var result = new List<(SectionDef, SectionConfig)>();
        foreach (var d in def.Sections)
        {
            byType.TryGetValue(d.Type, out var c);
            var cfg = new SectionConfig
            {
                Type = d.Type,
                Enabled = d.Required || (c?.Enabled ?? d.DefaultEnabled),
                Title = string.IsNullOrWhiteSpace(c?.Title) ? null : c!.Title!.Trim(),
                Options = []
            };
            if (SectionOptions.TryGetValue(d.Type, out var keys))
                foreach (var k in keys) cfg.Options[k] = c is not null && c.Options.TryGetValue(k, out var on) ? on : true;
            result.Add((d, cfg));
        }
        return result;
    }

    public static List<string> ValidateSections(TemplateDefinition def, IEnumerable<SectionConfig>? input)
    {
        var errors = new List<string>();
        if (input is null) return errors;
        var types = def.Sections.Select(s => s.Type).ToHashSet();
        foreach (var c in input)
        {
            if (!types.Contains(c.Type)) { errors.Add($"Bagian '{c.Type}' tidak ada di template ini."); continue; }
            if (c.Title is { Length: > 60 }) errors.Add($"Judul bagian '{c.Type}' maksimal 60 karakter.");
            foreach (var k in c.Options.Keys)
                if (!SectionOptions.TryGetValue(c.Type, out var ok) || !ok.Contains(k)) errors.Add($"Opsi '{k}' tidak tersedia untuk bagian '{c.Type}'.");
            var d = def.Sections.First(s => s.Type == c.Type);
            if (d.Required && !c.Enabled) errors.Add($"Bagian '{c.Type}' wajib dan tidak bisa dimatikan.");
        }
        return errors;
    }
}
