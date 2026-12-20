using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Models;
using WeddingApi.Services;

namespace WeddingApi.Data;

/// <summary>Katalog bawaan (orisinal): 6 template x versi 1 dan 10 tema. Entri yang belum ada ditambahkan; yang sudah ada tidak ditimpa.</summary>
public static class CatalogSeed
{
    private static SectionDef S(string type, string variant, bool required = false, bool on = true) => new(type, variant, required, on);

    private static ThemeTokens T(string ivory, string paper, string soft, string ink, string muted, string accent, string accentDeep, string ornament,
        string heading, string script, string body, int radius, string button, string orn,
        string? motion = null, string? cover = null, string? surface = null) =>
        new(new ThemeColors(ivory, paper, soft, ink, muted, accent, accentDeep, ornament), new ThemeFonts(heading, script, body), radius, button, orn, motion, cover, surface);

    public static async Task RunAsync(AppDbContext db, ILogger logger)
    {
        // Idempotent: menambahkan entri bawaan yang belum ada (berdasarkan Key) tanpa menimpa suntingan Super Admin.
        var haveThemes = (await db.Themes.Select(t => t.Key).ToListAsync()).ToHashSet();
        var haveTemplates = (await db.Templates.Select(t => t.Key).ToListAsync()).ToHashSet();
        var order = await db.Themes.CountAsync();
        var tplOrder = await db.Templates.CountAsync();

        // Template/tema yang butuh paket yang mengizinkan premium. Hanya berlaku untuk entri yang BARU dibuat seed (suntingan admin tidak ditimpa).
        HashSet<string> premiumThemes = ["soga-gold", "gunungan-mono", "newsprint-pop", "riso-duo"];
        HashSet<string> premiumTemplates = ["jawa", "zine"];

        var themes = new (string Key, string Name, string Desc, ThemeTokens Tokens)[]
        {
            ("classic-gold", "Klasik Emas", "Krem hangat dengan aksen mawar dan emas.",
                T("#faf6f0", "#fffdf9", "#f4e6e2", "#3b2f2f", "#7d6e69", "#b76e79", "#8e4a55", "#b8955a", "cormorant", "pinyon", "jost", 18, "pill", "line")),
            ("floral-blush", "Floral Blush", "Merah muda lembut dengan ornamen bunga.",
                T("#fff7f7", "#fffdfd", "#fbe3e6", "#4a3438", "#8a6f74", "#d07a8c", "#a8485f", "#c9a24f", "playfair", "greatvibes", "montserrat", 22, "pill", "floral")),
            ("modern-mono", "Modern Mono", "Hitam-putih bersih dengan satu aksen.",
                T("#f6f6f4", "#ffffff", "#ececea", "#1d1d1d", "#6b6b6b", "#1d1d1d", "#000000", "#9a9a9a", "inter", "none", "inter", 4, "square", "none")),
            ("traditional-maroon", "Tradisional Marun", "Marun dan emas tua, nuansa adat.",
                T("#faf3e8", "#fffaf1", "#efdcc3", "#3a2418", "#7a6050", "#9b2d30", "#6d1a1f", "#b58a2c", "baskerville", "pinyon", "lora", 8, "rounded", "dots")),
            ("sage-garden", "Taman Sage", "Hijau sage yang tenang dan segar.",
                T("#f4f6f1", "#fbfcf9", "#e1e8dc", "#2f3a2f", "#667566", "#6f8a6a", "#46603f", "#b09a5b", "lora", "dancing", "jost", 16, "rounded", "floral")),
            ("navy-gold", "Navy & Emas", "Biru tua elegan dengan emas.",
                T("#f3f4f8", "#fbfbfd", "#dfe3ef", "#1f2740", "#5f6785", "#3f5aa6", "#1f2f6b", "#b8955a", "playfair", "greatvibes", "jost", 12, "pill", "line")),
            ("soga-gold", "Soga & Emas", "Cokelat soga, emas tua, ornamen gunungan; muncul perlahan dan cover membelah.",
                T("#f4ece0", "#fbf6ec", "#e8dcc6", "#1f1b16", "#6b5f52", "#7a4a21", "#3b2412", "#9c7a2e", "cinzel", "none", "jost", 4, "square", "gunungan", "blur", "split")),
            ("gunungan-mono", "Gunungan Mono", "Hitam-putih bersih dengan garis ornamen gunungan.",
                T("#ffffff", "#ffffff", "#f1f1ef", "#111111", "#555555", "#111111", "#000000", "#111111", "cinzel", "none", "jost", 0, "square", "gunungan", "fade", "fade")),
            ("newsprint-pop", "Newsprint Pop", "Kertas koran, hitam pekat, oranye menyala, kuning stabilo; kartu bergaris dengan bayangan keras.",
                T("#e9e3d3", "#f6f1e4", "#ffe45c", "#121212", "#4a4a45", "#ff4d17", "#121212", "#1f3bff", "anton", "none", "spacemono", 0, "square", "burst", "stamp", "wipe", "brutal")),
            ("riso-duo", "Riso Duo", "Dua tinta ala risograf: magenta dan biru tua di atas kertas krem.",
                T("#f2e9e1", "#fbf5ee", "#ffb3d1", "#1b1464", "#4a4580", "#e5007d", "#1b1464", "#00a3a3", "anton", "none", "spacemono", 0, "square", "burst", "stamp", "wipe", "brutal")),
        };
        foreach (var t in themes.Where(x => !haveThemes.Contains(x.Key)))
        {
            db.Themes.Add(new Theme
            {
                Key = t.Key, Name = t.Name, Description = t.Desc, SortOrder = order++, IsPremium = premiumThemes.Contains(t.Key),
                TokensJson = JsonSerializer.Serialize(t.Tokens, DesignRules.Json)
            });
        }

        var templates = new (string Key, string Name, string Desc, string Theme, SectionDef[] Sections)[]
        {
            ("classic", "Classic", "Susunan lengkap dan tenang: sampul foto, kutipan, linimasa cerita, kartu acara.", "classic-gold",
                [S("hero", "overlay", true), S("quote", "centered"), S("couple", "cards"), S("story", "timeline"), S("events", "cards", true),
                 S("gallery", "masonry"), S("gift", "cards"), S("rsvp", "card", true), S("closing", "photo")]),
            ("floral", "Floral", "Foto di atas, kartu cerita, galeri kisi rapi; cocok dengan ornamen bunga.", "floral-blush",
                [S("hero", "split", true), S("quote", "centered"), S("couple", "cards"), S("story", "cards"), S("events", "cards", true),
                 S("gallery", "grid"), S("gift", "cards"), S("rsvp", "card", true), S("closing", "photo")]),
            ("modern-minimal", "Modern Minimal", "Tipografi besar tanpa foto sampul, jadwal berbentuk daftar, sedikit hiasan.", "modern-mono",
                [S("hero", "minimal", true), S("quote", "centered", false, false), S("couple", "inline"), S("story", "cards", false, false),
                 S("events", "list", true), S("gallery", "grid"), S("gift", "cards"), S("rsvp", "card", true), S("closing", "plain")]),
            ("traditional", "Traditional", "Nuansa adat: linimasa, kartu acara berbingkai, galeri mosaik.", "traditional-maroon",
                [S("hero", "overlay", true), S("quote", "centered"), S("couple", "cards"), S("story", "timeline"), S("events", "cards", true),
                 S("gallery", "masonry"), S("gift", "cards"), S("rsvp", "card", true), S("closing", "photo")]),
            ("jawa", "Javanese", "Hero berbingkai dengan monogram, ornamen gunungan, hitung mundur, galeri kisi; nuansa upacara.", "soga-gold",
                [S("hero", "framed", true), S("quote", "centered"), S("couple", "cards"), S("events", "cards", true), S("story", "timeline", false, false),
                 S("gallery", "grid"), S("gift", "cards"), S("rsvp", "card", true), S("closing", "photo")]),
            ("zine", "Zine / Poster", "Anti-mainstream: poster bertipografi raksasa, pita berjalan, polaroid miring, tracklist cerita, jadwal berbentuk tiket.", "newsprint-pop",
                [S("hero", "poster", true), S("quote", "pull"), S("couple", "polaroid"), S("story", "tracklist"), S("events", "ticket", true),
                 S("gallery", "collage"), S("gift", "cards"), S("rsvp", "card", true), S("closing", "poster")]),
        };
        for (var i = 0; i < templates.Length; i++)
        {
            var t = templates[i];
            if (haveTemplates.Contains(t.Key)) continue;
            var def = new TemplateDefinition([.. t.Sections]);
            var errors = DesignRules.ValidateDefinition(def);
            if (errors.Count > 0) throw new InvalidOperationException($"Seed template '{t.Key}' tidak valid: {string.Join("; ", errors)}");
            db.Templates.Add(new Template
            {
                Key = t.Key, Name = t.Name, Description = t.Desc, SortOrder = tplOrder++, DefaultThemeKey = t.Theme,
                IsPremium = premiumTemplates.Contains(t.Key),
                Versions =
                [
                    new TemplateVersion { Number = 1, ChangeNotes = "Versi awal.", DefinitionJson = JsonSerializer.Serialize(def, DesignRules.Json) }
                ]
            });
        }

        foreach (var th in themes)
        {
            var errs = DesignRules.ValidateTokens(th.Tokens);
            if (errs.Count > 0) throw new InvalidOperationException($"Seed tema '{th.Key}' tidak valid: {string.Join("; ", errs)}");
        }

        await db.SaveChangesAsync();
        logger.LogInformation("Katalog bawaan diperiksa: entri yang belum ada ditambahkan.");
    }
}
