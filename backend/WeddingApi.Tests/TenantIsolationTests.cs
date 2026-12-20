using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Xunit;

namespace WeddingApi.Tests;

/// <summary>Server API sungguhan (pipeline lengkap: auth, policy, filter, EF) di atas SQLite sementara.</summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "wedding-tests-" + Guid.NewGuid().ToString("N"));

    public const string SuperAdminEmail = "root@test.local";
    public const string SuperAdminPassword = "root-password-123";

    public ApiFactory()
    {
        Directory.CreateDirectory(_dir);
        // Variabel environment dipakai karena Program.cs membaca konfigurasi sejak awal.
        Set("Database__Provider", "Sqlite");
        Set("ConnectionStrings__Default", $"Data Source={Path.Combine(_dir, "test.db")}");
        Set("Jwt__Key", new string('k', 48));
        Set("Seed__AdminEmail", SuperAdminEmail);
        Set("Seed__AdminPassword", SuperAdminPassword);
        Set("Seed__SampleData", "false");
        Set("RateLimiting__Enabled", "false");
        Set("Payments__Provider", "mock");
        Set("Payments__Mock__Secret", "test-mock-secret");
        Set("Storage__Local__Path", Path.Combine(_dir, "uploads"));
        Set("Cors__AllowedOrigins__0", "http://localhost:5173");
    }

    private static void Set(string key, string value) => Environment.SetEnvironmentVariable(key, value);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, true); } catch { /* file mungkin masih terkunci; abaikan */ }
    }
}

[CollectionDefinition("api")]
public class ApiCollection : ICollectionFixture<ApiFactory>;

[Collection("api")]
public class TenantIsolationTests(ApiFactory factory)
{
    private const string Password = "password-panjang-123";

    // ---------- Helper ----------

    private sealed record Account(HttpClient Client, string Email, int TenantId);

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private HttpClient NewClient(string? token = null)
    {
        var c = factory.CreateClient();
        if (token is not null) c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    private async Task<Account> RegisterAsync(string name = "Studio")
    {
        var email = $"{Guid.NewGuid():N}@tenant.test";
        var res = await NewClient().PostAsJsonAsync("/api/auth/register", new { tenantName = name, email, password = Password });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await Json(res);
        return new Account(NewClient(body.GetProperty("token").GetString()), email, body.GetProperty("tenantId").GetInt32());
    }

    private async Task<HttpClient> SuperAdminAsync()
    {
        var res = await NewClient().PostAsJsonAsync("/api/auth/login",
            new { email = ApiFactory.SuperAdminEmail, password = ApiFactory.SuperAdminPassword });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return NewClient((await Json(res)).GetProperty("token").GetString());
    }

    private static async Task<(int Id, string Slug)> CreateInvitationAsync(HttpClient c, string title = "Pernikahan Uji", string? slug = null)
    {
        var res = await c.PostAsJsonAsync("/api/app/invitations", new { title, slug });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var b = await Json(res);
        return (b.GetProperty("id").GetInt32(), b.GetProperty("slug").GetString()!);
    }

    private static async Task<(int Id, string Slug)> CreatePublishedAsync(HttpClient c, string? slug = null)
    {
        var (id, s) = await CreateInvitationAsync(c, slug: slug);
        var settings = await c.PutAsJsonAsync($"/api/app/invitations/{id}/settings", new
        {
            brideName = "Ayu", brideFullName = "Ayu Lestari", groomName = "Budi", groomFullName = "Budi Santoso",
            timeZoneLabel = "WIB", utcOffsetMinutes = 420
        });
        Assert.Equal(HttpStatusCode.OK, settings.StatusCode);
        var ev = await c.PostAsJsonAsync($"/api/app/invitations/{id}/events", new
        {
            title = "Akad", eventDate = "2027-03-20", startTime = "08:00", venueName = "Gedung", address = "Jl. Contoh 1", sortOrder = 1
        });
        Assert.Equal(HttpStatusCode.Created, ev.StatusCode);
        var pub = await c.PostAsJsonAsync($"/api/app/invitations/{id}/status", new { status = "Published" });
        Assert.Equal(HttpStatusCode.OK, pub.StatusCode);
        return (id, s);
    }

    // ---------- Akses lintas tenant ----------

    [Fact]
    public async Task CustomerA_CannotSeeOrChangeCustomerB_Invitation()
    {
        var a = await RegisterAsync("A");
        var b = await RegisterAsync("B");
        var (bId, bSlug) = await CreateInvitationAsync(b.Client, "Milik B");
        await CreateInvitationAsync(a.Client, "Milik A");

        // Daftar milik A tidak memuat undangan B.
        var list = await Json(await a.Client.GetAsync("/api/app/invitations"));
        Assert.DoesNotContain(list.EnumerateArray(), i => i.GetProperty("slug").GetString() == bSlug);

        // Memanipulasi ID: semua operasi pada undangan B → 404 (bukan 403, agar keberadaan ID tidak bocor).
        var url = $"/api/app/invitations/{bId}";
        Assert.Equal(HttpStatusCode.NotFound, (await a.Client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.Client.PutAsJsonAsync(url, new { title = "Diretas", slug = "diretas-slug", autoApproveWishes = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.Client.PostAsJsonAsync($"{url}/status", new { status = "Archived" })).StatusCode);

        // B tetap utuh.
        var still = await Json(await b.Client.GetAsync(url));
        Assert.Equal("Milik B", still.GetProperty("title").GetString());
        Assert.Equal("Draft", still.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("settings")]
    [InlineData("events")]
    [InlineData("story")]
    [InlineData("gifts")]
    [InlineData("photos")]
    [InlineData("guests")]
    [InlineData("rsvps")]
    [InlineData("rsvps/export")]
    [InlineData("wishes")]
    [InlineData("dashboard")]
    public async Task CustomerA_CannotReadAnyChildResource_OfCustomerB(string resource)
    {
        var a = await RegisterAsync("A");
        var b = await RegisterAsync("B");
        var (bId, _) = await CreateInvitationAsync(b.Client);

        Assert.Equal(HttpStatusCode.NotFound, (await a.Client.GetAsync($"/api/app/invitations/{bId}/{resource}")).StatusCode);
        // Pemilik sebenarnya bisa mengaksesnya.
        Assert.Equal(HttpStatusCode.OK, (await b.Client.GetAsync($"/api/app/invitations/{bId}/{resource}")).StatusCode);
    }

    [Fact]
    public async Task CustomerA_CannotWriteInto_CustomerB_Invitation()
    {
        var a = await RegisterAsync("A");
        var b = await RegisterAsync("B");
        var (bId, _) = await CreateInvitationAsync(b.Client);
        var root = $"/api/app/invitations/{bId}";

        var guest = await a.Client.PostAsJsonAsync($"{root}/guests", new { name = "Penyusup", maxGuests = 2 });
        var ev = await a.Client.PostAsJsonAsync($"{root}/events", new { title = "X", eventDate = "2027-01-01", startTime = "08:00", venueName = "V", address = "A", sortOrder = 1 });
        var gift = await a.Client.PostAsJsonAsync($"{root}/gifts", new { bank = "Bank", accountNumber = "123456", accountHolder = "Palsu", sortOrder = 1 });
        Assert.Equal(HttpStatusCode.NotFound, guest.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, ev.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, gift.StatusCode);

        var guests = await Json(await b.Client.GetAsync($"{root}/guests"));
        Assert.Equal(0, guests.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task ChildIds_AreScopedToTheInvitationInTheRoute()
    {
        // Pemilik yang sama dengan dua undangan: id tamu dari undangan 1 tidak bisa dipakai lewat rute undangan 2.
        var a = await RegisterAsync();
        var (inv1, _) = await CreateInvitationAsync(a.Client, "Satu");
        var (inv2, _) = await CreateInvitationAsync(a.Client, "Dua");

        var created = await a.Client.PostAsJsonAsync($"/api/app/invitations/{inv1}/guests", new { name = "Tamu Satu", maxGuests = 2 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var guestId = (await Json(created)).GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.NotFound, (await a.Client.PutAsJsonAsync($"/api/app/invitations/{inv2}/guests/{guestId}", new { name = "Ubah", maxGuests = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.Client.DeleteAsync($"/api/app/invitations/{inv2}/guests/{guestId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.Client.PostAsync($"/api/app/invitations/{inv2}/guests/{guestId}/regenerate-link", null)).StatusCode);

        var guests = await Json(await a.Client.GetAsync($"/api/app/invitations/{inv1}/guests"));
        Assert.Equal("Tamu Satu", guests.GetProperty("items")[0].GetProperty("name").GetString());
    }

    // ---------- Peran dan autentikasi ----------

    [Fact]
    public async Task Roles_AreEnforcedOnEveryArea()
    {
        var customer = await RegisterAsync();
        var root = await SuperAdminAsync();

        // Anonim
        Assert.Equal(HttpStatusCode.Unauthorized, (await NewClient().GetAsync("/api/app/invitations")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await NewClient().GetAsync("/api/platform/tenants")).StatusCode);

        // Customer tidak boleh masuk panel platform
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.Client.GetAsync("/api/platform/tenants")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.Client.GetAsync("/api/platform/overview")).StatusCode);

        // Super Admin tidak terhubung ke tenant: tidak punya akses data customer, tetapi punya panel platform
        Assert.Equal(HttpStatusCode.Forbidden, (await root.GetAsync("/api/app/invitations")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await root.GetAsync("/api/platform/tenants")).StatusCode);
    }

    [Fact]
    public async Task ForgedToken_IsRejected()
    {
        var a = await RegisterAsync();
        var token = a.Client.DefaultRequestHeaders.Authorization!.Parameter!;
        var tampered = token[..^3] + (token.EndsWith("AAA") ? "BBB" : "AAA");
        Assert.Equal(HttpStatusCode.Unauthorized, (await NewClient(tampered).GetAsync("/api/app/invitations")).StatusCode);
    }

    [Fact]
    public async Task Register_RejectsDuplicateEmailAndWeakPassword()
    {
        var a = await RegisterAsync();
        var dup = await NewClient().PostAsJsonAsync("/api/auth/register", new { tenantName = "Lain", email = a.Email.ToUpperInvariant(), password = Password });
        Assert.Equal(HttpStatusCode.BadRequest, dup.StatusCode);

        var weak = await NewClient().PostAsJsonAsync("/api/auth/register", new { tenantName = "Lain", email = $"{Guid.NewGuid():N}@x.test", password = "pendek" });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
    }

    [Fact]
    public async Task Login_DoesNotRevealWhetherEmailExists()
    {
        var a = await RegisterAsync();
        var wrongPassword = await NewClient().PostAsJsonAsync("/api/auth/login", new { email = a.Email, password = "salah-salah-salah" });
        var unknownEmail = await NewClient().PostAsJsonAsync("/api/auth/login", new { email = "tidak-ada@x.test", password = "salah-salah-salah" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal((await Json(wrongPassword)).GetProperty("title").GetString(), (await Json(unknownEmail)).GetProperty("title").GetString());
    }

    // ---------- Halaman publik ----------

    [Fact]
    public async Task PublicPage_ShowsOnlyPublishedInvitations_AndOnlyPublicData()
    {
        var a = await RegisterAsync();
        var (id, slug) = await CreateInvitationAsync(a.Client);
        var pub = NewClient();

        // Draft → 404
        Assert.Equal(HttpStatusCode.NotFound, (await pub.GetAsync($"/api/public/i/{slug}")).StatusCode);

        // Terbit → 200, tanpa data internal
        (id, slug) = await CreatePublishedAsync(a.Client);
        await a.Client.PostAsJsonAsync($"/api/app/invitations/{id}/guests", new { name = "Tamu Rahasia", phone = "081234567890", maxGuests = 2 });
        var res = await pub.GetAsync($"/api/public/i/{slug}");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain("tenantId", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Tamu Rahasia", body);
        Assert.DoesNotContain("081234567890", body);

        // Nonaktif → 404 lagi
        Assert.Equal(HttpStatusCode.OK, (await a.Client.PostAsJsonAsync($"/api/app/invitations/{id}/status", new { status = "Disabled" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await pub.GetAsync($"/api/public/i/{slug}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await pub.GetAsync($"/api/public/i/{slug}/wishes")).StatusCode);
    }

    [Fact]
    public async Task GuestToken_OfAnotherInvitation_IsIgnored()
    {
        var a = await RegisterAsync("A");
        var b = await RegisterAsync("B");
        var (aId, _) = await CreatePublishedAsync(a.Client);
        var (_, bSlug) = await CreatePublishedAsync(b.Client);

        var guest = await Json(await a.Client.PostAsJsonAsync($"/api/app/invitations/{aId}/guests", new { name = "Tamu A", maxGuests = 3 }));
        var token = guest.GetProperty("slug").GetString()!;
        var pub = NewClient();

        // Token milik undangan A dipakai di undangan B: tidak dikenali.
        var view = await Json(await pub.GetAsync($"/api/public/i/{bSlug}?g={token}"));
        Assert.Equal(JsonValueKind.Null, view.GetProperty("guest").ValueKind);

        var rsvp = await pub.PostAsJsonAsync($"/api/public/i/{bSlug}/rsvp",
            new { name = "Siapa Saja", attending = true, guestCount = 1, guestToken = token });
        Assert.Equal(HttpStatusCode.OK, rsvp.StatusCode);

        // RSVP tamu A tidak tersentuh.
        var guests = await Json(await a.Client.GetAsync($"/api/app/invitations/{aId}/guests"));
        Assert.Equal(JsonValueKind.Null, guests.GetProperty("items")[0].GetProperty("attending").ValueKind);
    }

    [Fact]
    public async Task Wishes_WaitForApproval_WhenModerationIsManual()
    {
        var a = await RegisterAsync();
        var (id, slug) = await CreatePublishedAsync(a.Client);
        var pub = NewClient();

        // Undangan terbit tidak boleh ganti alamat, tetapi pengaturan moderasi tetap bisa diubah dengan slug yang sama.
        var upd = await a.Client.PutAsJsonAsync($"/api/app/invitations/{id}", new { title = "Pernikahan Uji", slug, autoApproveWishes = false });
        Assert.Equal(HttpStatusCode.OK, upd.StatusCode);

        var rsvp = await pub.PostAsJsonAsync($"/api/public/i/{slug}/rsvp",
            new { name = "Sahabat", attending = true, guestCount = 2, message = "Selamat berbahagia!" });
        Assert.Equal(HttpStatusCode.OK, rsvp.StatusCode);
        Assert.Equal("Pending", (await Json(rsvp)).GetProperty("wishStatus").GetString());

        var visible = await Json(await pub.GetAsync($"/api/public/i/{slug}/wishes"));
        Assert.Equal(0, visible.GetProperty("total").GetInt32());

        var pending = await Json(await a.Client.GetAsync($"/api/app/invitations/{id}/wishes?status=Pending"));
        var wishId = pending.GetProperty("items")[0].GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.NoContent,
            (await a.Client.PatchAsJsonAsync($"/api/app/invitations/{id}/wishes/{wishId}/status", new { status = "Approved" })).StatusCode);

        visible = await Json(await pub.GetAsync($"/api/public/i/{slug}/wishes"));
        Assert.Equal(1, visible.GetProperty("total").GetInt32());
    }

    // ---------- Penangguhan tenant ----------

    [Fact]
    public async Task SuspendedTenant_LosesAccessImmediately_AndPublicPagesClose()
    {
        var a = await RegisterAsync();
        var (_, slug) = await CreatePublishedAsync(a.Client);
        var root = await SuperAdminAsync();
        var pub = NewClient();
        Assert.Equal(HttpStatusCode.OK, (await pub.GetAsync($"/api/public/i/{slug}")).StatusCode);

        var suspend = await root.PatchAsJsonAsync($"/api/platform/tenants/{a.TenantId}/status", new { status = "Suspended" });
        Assert.Equal(HttpStatusCode.NoContent, suspend.StatusCode);

        // Token lama langsung tidak berlaku walau belum kedaluwarsa.
        Assert.Equal(HttpStatusCode.Forbidden, (await a.Client.GetAsync("/api/app/invitations")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await pub.GetAsync($"/api/public/i/{slug}")).StatusCode);
        var login = await NewClient().PostAsJsonAsync("/api/auth/login", new { email = a.Email, password = Password });
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);

        // Diaktifkan lagi → pulih.
        await root.PatchAsJsonAsync($"/api/platform/tenants/{a.TenantId}/status", new { status = "Active" });
        Assert.Equal(HttpStatusCode.OK, (await a.Client.GetAsync("/api/app/invitations")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await pub.GetAsync($"/api/public/i/{slug}")).StatusCode);
    }

    // ---------- Aturan bisnis di server ----------

    [Fact]
    public async Task InvitationLimit_IsEnforcedByTheServer_AndArchivingFreesASlot()
    {
        var a = await RegisterAsync();
        var ids = new List<int>();
        for (var i = 0; i < 3; i++) ids.Add((await CreateInvitationAsync(a.Client, $"Undangan {i}")).Id);

        var fourth = await a.Client.PostAsJsonAsync("/api/app/invitations", new { title = "Keempat" });
        Assert.Equal(HttpStatusCode.Conflict, fourth.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await a.Client.PostAsJsonAsync($"/api/app/invitations/{ids[0]}/status", new { status = "Archived" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await a.Client.PostAsJsonAsync("/api/app/invitations", new { title = "Keempat" })).StatusCode);
    }

    [Fact]
    public async Task Slug_MustBeValidAndGloballyUnique()
    {
        var a = await RegisterAsync("A");
        var b = await RegisterAsync("B");
        var slug = "uji-" + Guid.NewGuid().ToString("N")[..8];
        await CreateInvitationAsync(a.Client, slug: slug);

        // Dipakai tenant lain → ditolak (tanpa membocorkan siapa pemiliknya).
        Assert.Equal(HttpStatusCode.BadRequest, (await b.Client.PostAsJsonAsync("/api/app/invitations", new { title = "Sama", slug })).StatusCode);
        // Dicadangkan sistem / format salah.
        Assert.Equal(HttpStatusCode.BadRequest, (await b.Client.PostAsJsonAsync("/api/app/invitations", new { title = "X", slug = "admin" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await b.Client.PostAsJsonAsync("/api/app/invitations", new { title = "X", slug = "Ada Spasi" })).StatusCode);
    }

    [Fact]
    public async Task Publishing_RequiresNamesAndAnEvent()
    {
        var a = await RegisterAsync();
        var (id, _) = await CreateInvitationAsync(a.Client);
        var res = await a.Client.PostAsJsonAsync($"/api/app/invitations/{id}/status", new { status = "Published" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task PublishedSlug_CannotBeChanged_AndInvalidTransitionsAreRejected()
    {
        var a = await RegisterAsync();
        var (id, slug) = await CreatePublishedAsync(a.Client);

        var rename = await a.Client.PutAsJsonAsync($"/api/app/invitations/{id}", new { title = "Baru", slug = slug + "-baru", autoApproveWishes = true });
        Assert.Equal(HttpStatusCode.Conflict, rename.StatusCode);

        // Terbit → Draft tidak diizinkan.
        var back = await a.Client.PostAsJsonAsync($"/api/app/invitations/{id}/status", new { status = "Draft" });
        Assert.Equal(HttpStatusCode.Conflict, back.StatusCode);
    }

    [Fact]
    public async Task Upload_RejectsFilesThatAreNotRealImages()
    {
        var a = await RegisterAsync();
        var (id, _) = await CreateInvitationAsync(a.Client);

        var form = new MultipartFormDataContent();
        var fake = new ByteArrayContent("<?php echo 'bukan gambar'; ?>"u8.ToArray());
        fake.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg"); // Content-Type dipalsukan
        form.Add(fake, "file", "foto.jpg");

        var res = await a.Client.PostAsync($"/api/app/invitations/{id}/photos", form);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task AuditLog_RecordsKeyActions()
    {
        var a = await RegisterAsync();
        var (id, _) = await CreateInvitationAsync(a.Client);
        await a.Client.PostAsJsonAsync($"/api/app/invitations/{id}/status", new { status = "Archived" });

        var root = await SuperAdminAsync();
        var log = await Json(await root.GetAsync($"/api/platform/audit?tenantId={a.TenantId}&pageSize=100"));
        var actions = log.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("action").GetString()).ToList();
        Assert.Contains("auth.register", actions);
        Assert.Contains("invitation.create", actions);
        Assert.Contains("invitation.status", actions);
    }
}
