using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace WeddingApi.Tests;

/// <summary>Katalog template/tema, versi, dan snapshot terbit (Fase 2).</summary>
[Collection("api")]
public class DesignTests(ApiFactory factory)
{
    private const string Password = "password-panjang-123";

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private HttpClient NewClient(string? token = null)
    {
        var c = factory.CreateClient();
        if (token is not null) c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    private async Task<HttpClient> RegisterAsync()
    {
        var res = await NewClient().PostAsJsonAsync("/api/auth/register",
            new { tenantName = "Studio", email = $"{Guid.NewGuid():N}@tenant.test", password = Password });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return NewClient((await Json(res)).GetProperty("token").GetString());
    }

    private async Task<HttpClient> SuperAdminAsync()
    {
        var res = await NewClient().PostAsJsonAsync("/api/auth/login",
            new { email = ApiFactory.SuperAdminEmail, password = ApiFactory.SuperAdminPassword });
        return NewClient((await Json(res)).GetProperty("token").GetString());
    }

    private static async Task<(int Id, string Slug)> CreatePublishedAsync(HttpClient c)
    {
        var created = await Json(await c.PostAsJsonAsync("/api/app/invitations", new { title = "Uji Desain" }));
        var id = created.GetProperty("id").GetInt32();
        var slug = created.GetProperty("slug").GetString()!;
        await c.PutAsJsonAsync($"/api/app/invitations/{id}/settings", new
        {
            brideName = "Ayu", brideFullName = "Ayu Lestari", groomName = "Budi", groomFullName = "Budi Santoso",
            timeZoneLabel = "WIB", utcOffsetMinutes = 420
        });
        await c.PostAsJsonAsync($"/api/app/invitations/{id}/events", new
        {
            title = "Akad", eventDate = "2027-03-20", startTime = "08:00", venueName = "Gedung", address = "Jl. Contoh 1", sortOrder = 1
        });
        var pub = await c.PostAsJsonAsync($"/api/app/invitations/{id}/status", new { status = "Published" });
        Assert.Equal(HttpStatusCode.OK, pub.StatusCode);
        return (id, slug);
    }

    private static Task<HttpResponseMessage> SetBride(HttpClient c, int id, string name) =>
        c.PutAsJsonAsync($"/api/app/invitations/{id}/settings", new
        {
            brideName = name, brideFullName = "Ayu Lestari", groomName = "Budi", groomFullName = "Budi Santoso",
            timeZoneLabel = "WIB", utcOffsetMinutes = 420
        });

    private static async Task<JsonElement> PublicAsync(HttpClient pub, string slug) =>
        await Json(await pub.GetAsync($"/api/public/i/{slug}"));

    /// <summary>Bentuk PUT design dari GET design saat ini, dengan perubahan opsional.</summary>
    private static async Task<HttpResponseMessage> PutDesign(HttpClient c, int id, JsonElement current,
        int? versionId = null, string? themeKey = null, object? colors = null, object? sections = null)
    {
        var secs = sections ?? current.GetProperty("sections").EnumerateArray().Select(x => new
        {
            type = x.GetProperty("type").GetString(), enabled = x.GetProperty("enabled").GetBoolean(),
            title = x.GetProperty("title").ValueKind == JsonValueKind.Null ? null : x.GetProperty("title").GetString(),
            options = JsonSerializer.Deserialize<Dictionary<string, bool>>(x.GetProperty("options").GetRawText())
        }).ToArray();
        return await c.PutAsJsonAsync($"/api/app/invitations/{id}/design", new
        {
            templateVersionId = versionId ?? current.GetProperty("templateVersionId").GetInt32(),
            themeKey = themeKey ?? current.GetProperty("themeKey").GetString(),
            colorOverrides = colors ?? new Dictionary<string, string>(),
            sections = secs
        });
    }

    private static async Task<JsonElement> TemplateByKey(HttpClient root, string key) =>
        (await Json(await root.GetAsync("/api/platform/templates"))).EnumerateArray()
            .First(t => t.GetProperty("key").GetString() == key);

    // ---------- Katalog ----------

    [Fact]
    public async Task Catalog_IsPublic_AndHasTheFourOriginalTemplates()
    {
        var res = await NewClient().GetAsync("/api/public/catalog");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var cat = await Json(res);
        var keys = cat.GetProperty("templates").EnumerateArray().Select(t => t.GetProperty("key").GetString()).ToList();
        Assert.Contains("classic", keys);
        Assert.Contains("floral", keys);
        Assert.Contains("modern-minimal", keys);
        Assert.Contains("traditional", keys);
        Assert.True(cat.GetProperty("themes").GetArrayLength() >= 4);
    }

    [Fact]
    public async Task Catalog_HasJavaneseTemplate_WithMotionTokens()
    {
        var cat = await Json(await NewClient().GetAsync("/api/public/catalog"));
        var jawa = cat.GetProperty("templates").EnumerateArray().First(t => t.GetProperty("key").GetString() == "jawa");
        Assert.Equal("framed", jawa.GetProperty("sections")[0].GetProperty("variant").GetString());
        var soga = cat.GetProperty("themes").EnumerateArray().First(t => t.GetProperty("key").GetString() == "soga-gold");
        var tokens = soga.GetProperty("tokens");
        Assert.Equal("gunungan", tokens.GetProperty("ornament").GetString());
        Assert.Equal("blur", tokens.GetProperty("motion").GetString());
        Assert.Equal("split", tokens.GetProperty("coverEffect").GetString());
    }

    [Fact]
    public async Task Catalog_HasZineTemplate_WithBrutalSurface()
    {
        var cat = await Json(await NewClient().GetAsync("/api/public/catalog"));
        var zine = cat.GetProperty("templates").EnumerateArray().First(t => t.GetProperty("key").GetString() == "zine");
        Assert.Equal("poster", zine.GetProperty("sections")[0].GetProperty("variant").GetString());
        var theme = cat.GetProperty("themes").EnumerateArray().First(t => t.GetProperty("key").GetString() == "newsprint-pop");
        Assert.Equal("brutal", theme.GetProperty("tokens").GetProperty("surface").GetString());
        Assert.Equal("stamp", theme.GetProperty("tokens").GetProperty("motion").GetString());
    }

    [Theory]
    [InlineData("shake", "slide")]
    [InlineData("fade", "explode")]
    public async Task Theme_RejectsUnknownMotionOrCoverEffect(string motion, string cover)
    {
        var root = await SuperAdminAsync();
        var body = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(ThemeBody("m-" + Guid.NewGuid().ToString("N")[..6], "#aabbcc", "lora")))!;
        var tokens = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(body["tokens"].GetRawText())!;
        var payload = new Dictionary<string, object?>
        {
            ["key"] = body["key"], ["name"] = "Uji", ["description"] = "", ["isPremium"] = false, ["sortOrder"] = 50, ["status"] = "Active",
            ["tokens"] = new Dictionary<string, object?>(tokens.ToDictionary(kv => kv.Key, kv => (object?)kv.Value)) { ["motion"] = motion, ["coverEffect"] = cover }
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await root.PostAsJsonAsync("/api/platform/themes", payload)).StatusCode);
    }

    [Fact]
    public async Task CatalogManagement_IsSuperAdminOnly()
    {
        var customer = await RegisterAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/platform/templates")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/platform/themes")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await NewClient().GetAsync("/api/platform/templates")).StatusCode);
    }

    // ---------- Versi terbit ----------

    [Fact]
    public async Task PublishedPage_DoesNotChange_UntilRepublished()
    {
        var a = await RegisterAsync();
        var (id, slug) = await CreatePublishedAsync(a);
        var pub = NewClient();
        Assert.Equal("Ayu", (await PublicAsync(pub, slug)).GetProperty("settings").GetProperty("brideName").GetString());

        // Edit draft: halaman publik tetap, draft ditandai berubah, pratinjau menampilkan perubahan.
        Assert.Equal(HttpStatusCode.OK, (await SetBride(a, id, "Ayu Baru")).StatusCode);
        Assert.Equal("Ayu", (await PublicAsync(pub, slug)).GetProperty("settings").GetProperty("brideName").GetString());
        var detail = await Json(await a.GetAsync($"/api/app/invitations/{id}"));
        Assert.True(detail.GetProperty("hasUnpublishedChanges").GetBoolean());
        Assert.Equal(1, detail.GetProperty("publishedNumber").GetInt32());
        var preview = await Json(await a.GetAsync($"/api/app/invitations/{id}/preview"));
        Assert.Equal("Ayu Baru", preview.GetProperty("settings").GetProperty("brideName").GetString());

        // Terbitkan ulang → publik berubah, nomor naik, tidak ada perubahan tertunda.
        var re = await a.PostAsync($"/api/app/invitations/{id}/publish", null);
        Assert.Equal(HttpStatusCode.OK, re.StatusCode);
        Assert.Equal("Ayu Baru", (await PublicAsync(pub, slug)).GetProperty("settings").GetProperty("brideName").GetString());
        detail = await Json(await a.GetAsync($"/api/app/invitations/{id}"));
        Assert.False(detail.GetProperty("hasUnpublishedChanges").GetBoolean());
        Assert.Equal(2, detail.GetProperty("publishedNumber").GetInt32());

        var history = await Json(await a.GetAsync($"/api/app/invitations/{id}/publications"));
        Assert.Equal(2, history.GetArrayLength());
    }

    [Fact]
    public async Task Republish_RequiresAPublishedInvitation()
    {
        var a = await RegisterAsync();
        var created = await Json(await a.PostAsJsonAsync("/api/app/invitations", new { title = "Draft Saja" }));
        var res = await a.PostAsync($"/api/app/invitations/{created.GetProperty("id").GetInt32()}/publish", null);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task NewTemplateVersion_DoesNotChangeExistingInvitations_UntilCustomerUpdates()
    {
        var a = await RegisterAsync();
        var (id, slug) = await CreatePublishedAsync(a);
        var pub = NewClient();
        var root = await SuperAdminAsync();

        var design = await Json(await a.GetAsync($"/api/app/invitations/{id}/design"));
        Assert.Equal("classic", design.GetProperty("templateKey").GetString());
        Assert.False(design.GetProperty("updateAvailable").GetBoolean());
        var before = await PublicAsync(pub, slug);
        Assert.Equal(1, before.GetProperty("design").GetProperty("template").GetProperty("version").GetInt32());

        // Admin membuat versi 2: hero berganti varian.
        var tpl = await TemplateByKey(root, "classic");
        var sections = tpl.GetProperty("versions")[0].GetProperty("sections").EnumerateArray()
            .Select(s => new
            {
                type = s.GetProperty("type").GetString(),
                variant = s.GetProperty("type").GetString() == "hero" ? "split" : s.GetProperty("variant").GetString(),
                required = s.GetProperty("required").GetBoolean(),
                defaultEnabled = s.GetProperty("defaultEnabled").GetBoolean()
            }).ToArray();
        var add = await root.PostAsJsonAsync($"/api/platform/templates/{tpl.GetProperty("id").GetInt32()}/versions",
            new { changeNotes = "Hero split", sections });
        Assert.Equal(HttpStatusCode.Created, add.StatusCode);

        // Undangan tetap di v1, baik di draft maupun halaman publik; hanya ditandai ada pembaruan.
        design = await Json(await a.GetAsync($"/api/app/invitations/{id}/design"));
        Assert.Equal(1, design.GetProperty("templateVersion").GetInt32());
        Assert.Equal(2, design.GetProperty("latestVersion").GetInt32());
        Assert.True(design.GetProperty("updateAvailable").GetBoolean());
        var after = await PublicAsync(pub, slug);
        Assert.Equal("overlay", after.GetProperty("design").GetProperty("sections")[0].GetProperty("variant").GetString());

        // Customer memperbarui ke versi terbaru, tetapi publik baru berubah setelah diterbitkan ulang.
        var upd = await PutDesign(a, id, design, versionId: design.GetProperty("latestVersionId").GetInt32());
        Assert.Equal(HttpStatusCode.OK, upd.StatusCode);
        Assert.Equal("overlay", (await PublicAsync(pub, slug)).GetProperty("design").GetProperty("sections")[0].GetProperty("variant").GetString());
        Assert.Equal(HttpStatusCode.OK, (await a.PostAsync($"/api/app/invitations/{id}/publish", null)).StatusCode);
        var now = (await PublicAsync(pub, slug)).GetProperty("design");
        Assert.Equal(2, now.GetProperty("template").GetProperty("version").GetInt32());
        Assert.Equal("split", now.GetProperty("sections")[0].GetProperty("variant").GetString());
    }

    [Fact]
    public async Task ThemeEdit_AffectsDraftOnly_NotThePublishedSnapshot()
    {
        var a = await RegisterAsync();
        var (id, slug) = await CreatePublishedAsync(a);
        var pub = NewClient();
        var root = await SuperAdminAsync();

        var design = await Json(await a.GetAsync($"/api/app/invitations/{id}/design"));
        var themeKey = design.GetProperty("themeKey").GetString();
        var theme = (await Json(await root.GetAsync("/api/platform/themes"))).EnumerateArray()
            .First(t => t.GetProperty("key").GetString() == themeKey);
        var tokens = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(theme.GetProperty("tokens").GetRawText())!;
        var colors = JsonSerializer.Deserialize<Dictionary<string, string>>(tokens["colors"].GetRawText())!;
        var oldAccent = colors["accent"];
        colors["accent"] = "#123456";

        var put = await root.PutAsJsonAsync($"/api/platform/themes/{theme.GetProperty("id").GetInt32()}", new
        {
            key = themeKey, name = theme.GetProperty("name").GetString(), description = "diubah", isPremium = false, sortOrder = 0,
            status = "Active",
            tokens = new { colors, fonts = tokens["fonts"], radius = tokens["radius"].GetInt32(), buttonShape = tokens["buttonShape"].GetString(), ornament = tokens["ornament"].GetString() }
        });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        string Accent(JsonElement e) => e.GetProperty("design").GetProperty("theme").GetProperty("tokens").GetProperty("colors").GetProperty("accent").GetString()!;
        Assert.Equal(oldAccent, Accent(await PublicAsync(pub, slug)));
        Assert.Equal("#123456", Accent(await Json(await a.GetAsync($"/api/app/invitations/{id}/preview"))));
        Assert.True((await Json(await a.GetAsync($"/api/app/invitations/{id}"))).GetProperty("hasUnpublishedChanges").GetBoolean());

        await a.PostAsync($"/api/app/invitations/{id}/publish", null);
        Assert.Equal("#123456", Accent(await PublicAsync(pub, slug)));

        // pulihkan agar tes lain tidak terpengaruh
        colors["accent"] = oldAccent;
        await root.PutAsJsonAsync($"/api/platform/themes/{theme.GetProperty("id").GetInt32()}", new
        {
            key = themeKey, name = theme.GetProperty("name").GetString(), description = "", isPremium = false, sortOrder = 0, status = "Active",
            tokens = new { colors, fonts = tokens["fonts"], radius = tokens["radius"].GetInt32(), buttonShape = tokens["buttonShape"].GetString(), ornament = tokens["ornament"].GetString() }
        });
    }

    [Fact]
    public async Task ArchivedTemplate_StaysLiveForExistingInvitations_ButCannotBePickedAnymore()
    {
        var a = await RegisterAsync();
        var (id, slug) = await CreatePublishedAsync(a);
        var pub = NewClient();
        var root = await SuperAdminAsync();

        // Buat template khusus tes agar tidak mengganggu tes lain.
        var key = "uji-" + Guid.NewGuid().ToString("N")[..6];
        var sections = new[]
        {
            new { type = "hero", variant = "minimal", required = true, defaultEnabled = true },
            new { type = "rsvp", variant = "card", required = true, defaultEnabled = true }
        };
        var created = await Json(await root.PostAsJsonAsync("/api/platform/templates", new
        {
            key, name = "Uji", description = "", isPremium = false, sortOrder = 99, defaultThemeKey = "classic-gold", status = "Active", sections
        }));
        var versionId = created.GetProperty("versions")[0].GetProperty("id").GetInt32();
        var templateId = created.GetProperty("id").GetInt32();

        var design = await Json(await a.GetAsync($"/api/app/invitations/{id}/design"));
        Assert.Equal(HttpStatusCode.OK, (await PutDesign(a, id, design, versionId: versionId,
            sections: new[] { new { type = "hero", enabled = true, title = (string?)null, options = new Dictionary<string, bool>() } })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await a.PostAsync($"/api/app/invitations/{id}/publish", null)).StatusCode);

        // Arsipkan template.
        var tpl = await TemplateByKey(root, key);
        var arch = await root.PutAsJsonAsync($"/api/platform/templates/{templateId}", new
        {
            key, name = "Uji", description = "", isPremium = false, sortOrder = 99, defaultThemeKey = "classic-gold", status = "Archived"
        });
        Assert.Equal(HttpStatusCode.OK, arch.StatusCode);

        // Undangan yang sudah tayang tidak terganggu.
        Assert.Equal(HttpStatusCode.OK, (await pub.GetAsync($"/api/public/i/{slug}")).StatusCode);
        Assert.Equal(key, (await PublicAsync(pub, slug)).GetProperty("design").GetProperty("template").GetProperty("key").GetString());
        // Tidak muncul di katalog dan tidak bisa dipilih customer lain.
        var cat = await Json(await pub.GetAsync("/api/public/catalog"));
        Assert.DoesNotContain(cat.GetProperty("templates").EnumerateArray(), t => t.GetProperty("key").GetString() == key);
        var b = await RegisterAsync();
        var (bid, _) = await CreatePublishedAsync(b);
        var bdesign = await Json(await b.GetAsync($"/api/app/invitations/{bid}/design"));
        Assert.Equal(HttpStatusCode.BadRequest, (await PutDesign(b, bid, bdesign, versionId: versionId)).StatusCode);
        _ = tpl;
    }

    [Fact]
    public async Task CannotRetireTheOnlyActiveVersion()
    {
        var root = await SuperAdminAsync();
        var key = "satu-" + Guid.NewGuid().ToString("N")[..6];
        var created = await Json(await root.PostAsJsonAsync("/api/platform/templates", new
        {
            key, name = "Satu", description = "", isPremium = false, sortOrder = 98, defaultThemeKey = "classic-gold", status = "Archived",
            sections = new[] { new { type = "hero", variant = "overlay", required = true, defaultEnabled = true } }
        }));
        var res = await root.PatchAsJsonAsync(
            $"/api/platform/templates/{created.GetProperty("id").GetInt32()}/versions/{created.GetProperty("versions")[0].GetProperty("id").GetInt32()}/status",
            new { status = "Retired" });
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    // ---------- Validasi: tanpa kode/CSS bebas ----------

    [Theory]
    [InlineData("#12345")]                          // pendek
    [InlineData("red")]                             // nama warna
    [InlineData("#12345g")]                         // bukan hex
    [InlineData("#fff;background:url(//x)")]        // upaya injeksi CSS
    [InlineData("url(javascript:alert(1))")]
    public async Task Theme_RejectsInvalidColors(string accent)
    {
        var root = await SuperAdminAsync();
        var res = await root.PostAsJsonAsync("/api/platform/themes", ThemeBody("bad-" + Guid.NewGuid().ToString("N")[..6], accent, "cormorant"));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Theory]
    [InlineData("Comic Sans; } body{display:none")]
    [InlineData("unknown")]
    public async Task Theme_RejectsFontsOutsideTheAllowlist(string font)
    {
        var root = await SuperAdminAsync();
        var res = await root.PostAsJsonAsync("/api/platform/themes", ThemeBody("bad-" + Guid.NewGuid().ToString("N")[..6], "#aabbcc", font));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Theme_ValidTokens_AreAccepted()
    {
        var root = await SuperAdminAsync();
        var res = await root.PostAsJsonAsync("/api/platform/themes", ThemeBody("ok-" + Guid.NewGuid().ToString("N")[..6], "#aabbcc", "lora"));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
    }

    private static object ThemeBody(string key, string accent, string headingFont) => new
    {
        key, name = "Uji", description = "", isPremium = false, sortOrder = 50, status = "Active",
        tokens = new
        {
            colors = new { ivory = "#faf6f0", paper = "#ffffff", soft = "#eeeeee", ink = "#222222", muted = "#777777", accent, accentDeep = "#333333", ornament = "#b8955a" },
            fonts = new { heading = headingFont, script = "pinyon", body = "jost" },
            radius = 12, buttonShape = "pill", ornament = "line"
        }
    };

    [Fact]
    public async Task Template_RejectsUnknownSectionsVariantsAndMissingHero()
    {
        var root = await SuperAdminAsync();
        object Body(object[] sections) => new
        {
            key = "t-" + Guid.NewGuid().ToString("N")[..6], name = "X", description = "", isPremium = false, sortOrder = 90,
            defaultThemeKey = "classic-gold", status = "Archived", sections
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await root.PostAsJsonAsync("/api/platform/templates",
            Body([new { type = "script", variant = "x", required = false, defaultEnabled = true }]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await root.PostAsJsonAsync("/api/platform/templates",
            Body([new { type = "hero", variant = "neon", required = true, defaultEnabled = true }]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await root.PostAsJsonAsync("/api/platform/templates",
            Body([new { type = "rsvp", variant = "card", required = true, defaultEnabled = true }]))).StatusCode);
    }

    // ---------- Pengaturan desain customer ----------

    [Fact]
    public async Task Design_ValidatesSectionsOptionsAndColors()
    {
        var a = await RegisterAsync();
        var (id, _) = await CreatePublishedAsync(a);
        var design = await Json(await a.GetAsync($"/api/app/invitations/{id}/design"));

        // Bagian wajib tidak boleh dimatikan.
        Assert.Equal(HttpStatusCode.BadRequest, (await PutDesign(a, id, design, sections: new[]
            { new { type = "hero", enabled = false, title = (string?)null, options = new Dictionary<string, bool>() } })).StatusCode);
        // Opsi yang tidak dikenal.
        Assert.Equal(HttpStatusCode.BadRequest, (await PutDesign(a, id, design, sections: new[]
            { new { type = "events", enabled = true, title = (string?)null, options = new Dictionary<string, bool> { ["runScript"] = true } } })).StatusCode);
        // Warna bukan hex / kunci warna asing.
        Assert.Equal(HttpStatusCode.BadRequest, (await PutDesign(a, id, design, colors: new Dictionary<string, string> { ["accent"] = "url(x)" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PutDesign(a, id, design, colors: new Dictionary<string, string> { ["background"] = "#ffffff" })).StatusCode);
        // Tema tidak ada.
        Assert.Equal(HttpStatusCode.BadRequest, (await PutDesign(a, id, design, themeKey: "tidak-ada")).StatusCode);

        // Pengaturan yang sah tersimpan dan muncul di pratinjau.
        var ok = await PutDesign(a, id, design, themeKey: "navy-gold", colors: new Dictionary<string, string> { ["accent"] = "#112233" },
            sections: new[]
            {
                new { type = "events", enabled = true, title = "Jadwal Acara", options = new Dictionary<string, bool> { ["showMap"] = false } },
                new { type = "gallery", enabled = false, title = (string?)null, options = new Dictionary<string, bool>() }
            });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var preview = (await Json(await a.GetAsync($"/api/app/invitations/{id}/preview"))).GetProperty("design");
        Assert.Equal("navy-gold", preview.GetProperty("theme").GetProperty("key").GetString());
        Assert.Equal("#112233", preview.GetProperty("theme").GetProperty("tokens").GetProperty("colors").GetProperty("accent").GetString());
        var secs = preview.GetProperty("sections").EnumerateArray().ToList();
        Assert.DoesNotContain(secs, s => s.GetProperty("type").GetString() == "gallery");
        var events = secs.First(s => s.GetProperty("type").GetString() == "events");
        Assert.Equal("Jadwal Acara", events.GetProperty("title").GetString());
        Assert.False(events.GetProperty("options").GetProperty("showMap").GetBoolean());
    }

    // ---------- Isolasi ----------

    [Fact]
    public async Task CustomerA_CannotReadOrChangeDesign_OfCustomerB()
    {
        var a = await RegisterAsync();
        var b = await RegisterAsync();
        var (bId, _) = await CreatePublishedAsync(b);
        var bDesign = await Json(await b.GetAsync($"/api/app/invitations/{bId}/design"));

        Assert.Equal(HttpStatusCode.NotFound, (await a.GetAsync($"/api/app/invitations/{bId}/design")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.GetAsync($"/api/app/invitations/{bId}/preview")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.GetAsync($"/api/app/invitations/{bId}/publications")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.PostAsync($"/api/app/invitations/{bId}/publish", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PutDesign(a, bId, bDesign, themeKey: "navy-gold")).StatusCode);
        Assert.Equal("classic-gold", (await Json(await b.GetAsync($"/api/app/invitations/{bId}/design"))).GetProperty("themeKey").GetString());
    }
}
