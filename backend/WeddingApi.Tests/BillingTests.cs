using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using WeddingApi.Controllers;
using WeddingApi.Data;
using WeddingApi.Models;
using WeddingApi.Services;
using Xunit;

namespace WeddingApi.Tests;

/// <summary>Paket, batas di server, checkout, webhook bertanda tangan, dan laporan (Fase 3a).</summary>
[Collection("api")]
public class BillingTests(ApiFactory factory)
{
    private const string Password = "password-panjang-123";

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private HttpClient NewClient(string? token = null)
    {
        var c = factory.CreateClient();
        if (token is not null) c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return c;
    }

    private sealed record Account(HttpClient Client, int TenantId);

    private async Task<Account> RegisterAsync()
    {
        var res = await NewClient().PostAsJsonAsync("/api/auth/register",
            new { tenantName = "Studio", email = $"{Guid.NewGuid():N}@tenant.test", password = Password });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await Json(res);
        return new Account(NewClient(body.GetProperty("token").GetString()), body.GetProperty("tenantId").GetInt32());
    }

    private async Task<HttpClient> SuperAdminAsync()
    {
        var res = await NewClient().PostAsJsonAsync("/api/auth/login",
            new { email = ApiFactory.SuperAdminEmail, password = ApiFactory.SuperAdminPassword });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return NewClient((await Json(res)).GetProperty("token").GetString());
    }

    private async Task<T> WithDb<T>(Func<AppDbContext, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<TenantScope>().Bypass = true;
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>Paket uji dengan batas kecil. Kunci unik supaya tidak bentrok dengan tes lain yang berbagi database.</summary>
    private async Task<(string Key, long Price)> NewPlanAsync(int invitations = 1, int guests = 2, int photos = 1, bool premium = false, long price = 50_000, int days = 30)
    {
        var key = "t-" + Guid.NewGuid().ToString("N")[..10];
        var root = await SuperAdminAsync();
        var res = await root.PostAsJsonAsync("/api/platform/plans", new
        {
            key, name = "Uji " + key, description = "", priceIdr = price, durationDays = days,
            maxInvitations = invitations, maxGuestsPerInvitation = guests, maxPhotosPerInvitation = photos,
            allowPremiumTemplates = premium, active = true, sortOrder = 50
        });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (key, price);
    }

    private static async Task<JsonElement> CheckoutAsync(HttpClient c, string planKey)
    {
        var res = await c.PostAsJsonAsync("/api/app/billing/checkout", new { planKey });
        Assert.True(res.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK, $"checkout: {res.StatusCode}");
        return await Json(res);
    }

    /// <summary>Beli dan "bayar" lewat penyedia tiruan (notifikasi bertanda tangan diproses backend).</summary>
    private static async Task<JsonElement> BuyAsync(HttpClient c, string planKey)
    {
        var order = await CheckoutAsync(c, planKey);
        var res = await c.PostAsJsonAsync($"/api/app/billing/orders/{order.GetProperty("id").GetInt32()}/simulate", new { outcome = "paid" });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var paid = await Json(res);
        Assert.Equal("Paid", paid.GetProperty("status").GetString());
        return paid;
    }

    private static async Task<JsonElement> SummaryAsync(HttpClient c) => await Json(await c.GetAsync("/api/app/billing"));

    private static async Task<int> CreateInvitationAsync(HttpClient c, string title = "Uji Paket")
    {
        var res = await c.PostAsJsonAsync("/api/app/invitations", new { title });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await Json(res)).GetProperty("id").GetInt32();
    }

    private static async Task AssertPlanLimit(HttpResponseMessage res)
    {
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("plan_limit", (await Json(res)).GetProperty("code").GetString());
    }

    // ---------- Paket dan checkout ----------

    [Fact]
    public async Task NewTenant_IsOnFreePlan_AndPublicPlansListIsAvailable()
    {
        var plans = await Json(await NewClient().GetAsync("/api/public/plans"));
        var keys = plans.EnumerateArray().Select(p => p.GetProperty("key").GetString()).ToList();
        Assert.Contains("free", keys);
        Assert.Contains("premium", keys);

        var a = await RegisterAsync();
        var s = await SummaryAsync(a.Client);
        Assert.True(s.GetProperty("isFree").GetBoolean());
        Assert.Equal("free", s.GetProperty("plan").GetProperty("key").GetString());
    }

    [Fact]
    public async Task Checkout_UsesServerPrice_AndRejectsFreeOrUnknownPlans()
    {
        var a = await RegisterAsync();
        var (key, price) = await NewPlanAsync(price: 75_000);

        // Nominal dari klien diabaikan: DTO hanya menerima kunci paket.
        var res = await a.Client.PostAsJsonAsync("/api/app/billing/checkout", new { planKey = key, amountIdr = 1 });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var order = await Json(res);
        Assert.Equal(price, order.GetProperty("amountIdr").GetInt64());
        Assert.Equal("Pending", order.GetProperty("status").GetString());

        Assert.Equal(HttpStatusCode.Conflict, (await a.Client.PostAsJsonAsync("/api/app/billing/checkout", new { planKey = "free" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await a.Client.PostAsJsonAsync("/api/app/billing/checkout", new { planKey = "tidak-ada" })).StatusCode);

        // Checkout kedua untuk paket yang sama memakai ulang pesanan tertunda (tidak menumpuk).
        var again = await Json(await a.Client.PostAsJsonAsync("/api/app/billing/checkout", new { planKey = key }));
        Assert.Equal(order.GetProperty("id").GetInt32(), again.GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Order_StaysPending_UntilBackendVerifiesPayment()
    {
        var a = await RegisterAsync();
        var (key, _) = await NewPlanAsync();
        var order = await CheckoutAsync(a.Client, key);
        var id = order.GetProperty("id").GetInt32();

        var fresh = await Json(await a.Client.GetAsync($"/api/app/billing/orders/{id}"));
        Assert.Equal("Pending", fresh.GetProperty("status").GetString());
        Assert.True((await SummaryAsync(a.Client)).GetProperty("isFree").GetBoolean());

        // Tidak ada endpoint pelanggan yang bisa menandai lunas secara langsung.
        Assert.NotEqual(HttpStatusCode.OK, (await a.Client.PutAsJsonAsync($"/api/app/billing/orders/{id}", new { status = "Paid" })).StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, (await a.Client.PostAsJsonAsync($"/api/app/billing/orders/{id}/status", new { status = "Paid" })).StatusCode);
    }

    [Fact]
    public async Task Payment_ActivatesPlan_AndLimitsAreEnforcedByTheServer()
    {
        var a = await RegisterAsync();
        var (key, _) = await NewPlanAsync(invitations: 1, guests: 2);
        await BuyAsync(a.Client, key);

        var s = await SummaryAsync(a.Client);
        Assert.False(s.GetProperty("isFree").GetBoolean());
        Assert.Equal(key, s.GetProperty("plan").GetProperty("key").GetString());

        var inv = await CreateInvitationAsync(a.Client);
        await AssertPlanLimit(await a.Client.PostAsJsonAsync("/api/app/invitations", new { title = "Kedua" }));

        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.Created, (await a.Client.PostAsJsonAsync($"/api/app/invitations/{inv}/guests", new { name = $"Tamu {i}", maxGuests = 2 })).StatusCode);
        await AssertPlanLimit(await a.Client.PostAsJsonAsync($"/api/app/invitations/{inv}/guests", new { name = "Tamu 3", maxGuests = 2 }));
        await AssertPlanLimit(await a.Client.PostAsJsonAsync($"/api/app/invitations/{inv}/guests/bulk",
            new { guests = new[] { new { name = "Massal Satu", maxGuests = 2 } } }));
    }

    [Fact]
    public async Task PremiumTemplatesAndThemes_NeedAPlanThatAllowsThem()
    {
        var a = await RegisterAsync();
        var inv = await CreateInvitationAsync(a.Client);
        var catalog = await Json(await NewClient().GetAsync("/api/public/catalog"));
        var zineVersion = catalog.GetProperty("templates").EnumerateArray().First(t => t.GetProperty("key").GetString() == "zine").GetProperty("versionId").GetInt32();

        var design = await Json(await a.Client.GetAsync($"/api/app/invitations/{inv}/design"));
        Task<HttpResponseMessage> Put(int? version, string? theme) => a.Client.PutAsJsonAsync($"/api/app/invitations/{inv}/design", new
        {
            templateVersionId = version ?? design.GetProperty("templateVersionId").GetInt32(),
            themeKey = theme ?? design.GetProperty("themeKey").GetString(),
            colorOverrides = new Dictionary<string, string>(),
            sections = design.GetProperty("sections").EnumerateArray().Select(x => new
            {
                type = x.GetProperty("type").GetString(), enabled = x.GetProperty("enabled").GetBoolean(),
                title = (string?)null, options = JsonSerializer.Deserialize<Dictionary<string, bool>>(x.GetProperty("options").GetRawText())
            }).ToArray()
        });

        await AssertPlanLimit(await Put(zineVersion, "navy-gold"));  // template premium
        await AssertPlanLimit(await Put(null, "riso-duo"));          // tema premium
        Assert.Equal(HttpStatusCode.OK, (await Put(null, "navy-gold")).StatusCode); // yang gratis tetap boleh

        var (key, _) = await NewPlanAsync(invitations: 5, premium: true);
        await BuyAsync(a.Client, key);
        Assert.Equal(HttpStatusCode.OK, (await Put(zineVersion, "riso-duo")).StatusCode);
    }

    // ---------- Webhook ----------

    private async Task<(int OrderId, string Ref, long Amount)> PendingOrderAsync(HttpClient c, string planKey)
    {
        var order = await CheckoutAsync(c, planKey);
        var id = order.GetProperty("id").GetInt32();
        var (reference, amount) = await WithDb(async db =>
        {
            var o = await db.Orders.AsNoTracking().FirstAsync(x => x.Id == id);
            return (o.ProviderRef!, o.AmountIdr);
        });
        return (id, reference, amount);
    }

    private Task<HttpResponseMessage> PostWebhook(string body, string? signature)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/payments/webhook/mock") { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        if (signature is not null) req.Headers.Add(MockPaymentProvider.SignatureHeader, signature);
        return NewClient().SendAsync(req);
    }

    private (string Body, string Sig) Signed(string reference, PaymentOutcome outcome, long amount, string? eventId = null) =>
        factory.Services.GetRequiredService<MockPaymentProvider>().BuildSigned(reference, outcome, amount, eventId);

    private async Task<string> StatusAsync(HttpClient c, int id) =>
        (await Json(await c.GetAsync($"/api/app/billing/orders/{id}"))).GetProperty("status").GetString()!;

    [Fact]
    public async Task Webhook_RejectsBadSignatureAndWrongAmount_ThenIsIdempotent()
    {
        var a = await RegisterAsync();
        var (key, _) = await NewPlanAsync();
        var (id, reference, amount) = await PendingOrderAsync(a.Client, key);

        var (body, sig) = Signed(reference, PaymentOutcome.Paid, amount, "evt-fixed-1");
        Assert.Equal(HttpStatusCode.BadRequest, (await PostWebhook(body, null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostWebhook(body, new string('0', sig.Length))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostWebhook(body.Replace("paid", "Paid "), sig)).StatusCode); // isi diubah, tanda tangan lama
        Assert.Equal("Pending", await StatusAsync(a.Client, id));

        // Tanda tangan sah tetapi nominal tidak cocok: ditolak, status tidak berubah.
        var (badBody, badSig) = Signed(reference, PaymentOutcome.Paid, amount - 1);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await PostWebhook(badBody, badSig)).StatusCode);
        Assert.Equal("Pending", await StatusAsync(a.Client, id));

        Assert.Equal(HttpStatusCode.OK, (await PostWebhook(body, sig)).StatusCode);
        Assert.Equal("Paid", await StatusAsync(a.Client, id));
        Assert.False((await SummaryAsync(a.Client)).GetProperty("isFree").GetBoolean());

        // Notifikasi yang sama dikirim ulang: diterima (200) tetapi tidak mengaktifkan langganan kedua.
        var replay = await PostWebhook(body, sig);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal("Duplicate", (await Json(replay)).GetProperty("result").GetString());
        var subs = await WithDb(db => db.Subscriptions.CountAsync(s => s.TenantId == a.TenantId));
        Assert.Equal(1, subs);

        // Notifikasi gagal susulan tidak membuka kembali pesanan yang sudah lunas.
        var (lateBody, lateSig) = Signed(reference, PaymentOutcome.Failed, amount);
        Assert.Equal(HttpStatusCode.OK, (await PostWebhook(lateBody, lateSig)).StatusCode);
        Assert.Equal("Paid", await StatusAsync(a.Client, id));
    }

    [Fact]
    public async Task Webhook_ForUnknownReference_ChangesNothing()
    {
        var (body, sig) = Signed("mock_tidak_ada", PaymentOutcome.Paid, 1000);
        var res = await PostWebhook(body, sig);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("UnknownOrder", (await Json(res)).GetProperty("result").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await NewClient().PostAsync("/api/payments/webhook/penyedia-lain", new StringContent("{}"))).StatusCode);
    }

    [Fact]
    public async Task FailedOrExpiredPayment_DoesNotActivateAnything()
    {
        var a = await RegisterAsync();
        var (key, _) = await NewPlanAsync();
        var order = await CheckoutAsync(a.Client, key);
        var res = await a.Client.PostAsJsonAsync($"/api/app/billing/orders/{order.GetProperty("id").GetInt32()}/simulate", new { outcome = "failed" });
        Assert.Equal("Failed", (await Json(res)).GetProperty("status").GetString());
        Assert.True((await SummaryAsync(a.Client)).GetProperty("isFree").GetBoolean());
    }

    // ---------- Langganan ----------

    [Fact]
    public async Task SamePlanRenewal_ExtendsEndDate_AndAnotherPlanReplacesIt()
    {
        var a = await RegisterAsync();
        var (key, _) = await NewPlanAsync(days: 30);
        await BuyAsync(a.Client, key);
        await BuyAsync(a.Client, key);

        var subs = await WithDb(db => db.Subscriptions.AsNoTracking().Where(s => s.TenantId == a.TenantId).ToListAsync());
        var only = Assert.Single(subs);
        Assert.Equal(SubscriptionStatus.Active, only.Status);
        Assert.InRange((only.EndsAt!.Value - only.StartsAt).TotalDays, 59.9, 60.1);

        var (other, _) = await NewPlanAsync(days: 10, price: 20_000);
        await BuyAsync(a.Client, other);
        subs = await WithDb(db => db.Subscriptions.AsNoTracking().Where(s => s.TenantId == a.TenantId).ToListAsync());
        Assert.Equal(2, subs.Count);
        Assert.Single(subs, s => s.Status == SubscriptionStatus.Active);
        Assert.Equal(other, (await SummaryAsync(a.Client)).GetProperty("plan").GetProperty("key").GetString());
    }

    [Fact]
    public async Task ExpiredSubscription_FallsBackToFreeLimits_WithoutDeletingData()
    {
        var a = await RegisterAsync();
        var (key, _) = await NewPlanAsync(invitations: 4);
        await BuyAsync(a.Client, key);
        for (var i = 0; i < 4; i++) await CreateInvitationAsync(a.Client, $"Undangan {i}");

        await WithDb(async db =>
        {
            foreach (var s in await db.Subscriptions.Where(x => x.TenantId == a.TenantId).ToListAsync()) s.EndsAt = DateTime.UtcNow.AddMinutes(-1);
            return await db.SaveChangesAsync();
        });

        Assert.True((await SummaryAsync(a.Client)).GetProperty("isFree").GetBoolean());
        await AssertPlanLimit(await a.Client.PostAsJsonAsync("/api/app/invitations", new { title = "Baru" })); // batas Gratis (3) sudah terlampaui
        var list = await Json(await a.Client.GetAsync("/api/app/invitations"));
        Assert.Equal(4, list.GetArrayLength()); // data lama tidak dihapus
    }

    // ---------- Isolasi tenant ----------

    [Fact]
    public async Task Orders_AreIsolatedPerTenant()
    {
        var a = await RegisterAsync();
        var b = await RegisterAsync();
        var (key, _) = await NewPlanAsync();
        var order = await CheckoutAsync(a.Client, key);
        var id = order.GetProperty("id").GetInt32();

        Assert.Equal(HttpStatusCode.NotFound, (await b.Client.GetAsync($"/api/app/billing/orders/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await b.Client.PostAsJsonAsync($"/api/app/billing/orders/{id}/simulate", new { outcome = "paid" })).StatusCode);
        Assert.Equal(0, (await Json(await b.Client.GetAsync("/api/app/billing/orders"))).GetArrayLength());
        Assert.Equal("Pending", await StatusAsync(a.Client, id));
    }

    // ---------- Panel platform ----------

    [Fact]
    public async Task PlatformPlans_AreSuperAdminOnly_AndTheFreePlanIsProtected()
    {
        var a = await RegisterAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await a.Client.GetAsync("/api/platform/plans")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await a.Client.GetAsync("/api/platform/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await a.Client.GetAsync("/api/platform/reports/revenue")).StatusCode);

        var root = await SuperAdminAsync();
        var free = (await Json(await root.GetAsync("/api/platform/plans"))).EnumerateArray().First(p => p.GetProperty("key").GetString() == "free");
        object Body(long price, bool active) => new
        {
            key = "free", name = "Gratis", description = "", priceIdr = price, durationDays = 0, maxInvitations = 3,
            maxGuestsPerInvitation = 100, maxPhotosPerInvitation = 15, allowPremiumTemplates = false, active, sortOrder = 0
        };
        var id = free.GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.Conflict, (await root.PutAsJsonAsync($"/api/platform/plans/{id}", Body(1000, true))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await root.PutAsJsonAsync($"/api/platform/plans/{id}", Body(0, false))).StatusCode);

        var dup = await root.PostAsJsonAsync("/api/platform/plans", new
        {
            key = "premium", name = "Dobel", description = "", priceIdr = 1000, durationDays = 30, maxInvitations = 1,
            maxGuestsPerInvitation = 1, maxPhotosPerInvitation = 1, allowPremiumTemplates = false, active = true, sortOrder = 9
        });
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        var paidWithoutDuration = await root.PostAsJsonAsync("/api/platform/plans", new
        {
            key = "t-" + Guid.NewGuid().ToString("N")[..8], name = "Tanpa durasi", description = "", priceIdr = 1000, durationDays = 0, maxInvitations = 1,
            maxGuestsPerInvitation = 1, maxPhotosPerInvitation = 1, allowPremiumTemplates = false, active = true, sortOrder = 9
        });
        Assert.Equal(HttpStatusCode.Conflict, paidWithoutDuration.StatusCode);
    }

    [Fact]
    public async Task PriceChange_DoesNotAffectExistingOrders_AndInactivePlansCannotBeBought()
    {
        var a = await RegisterAsync();
        var (key, price) = await NewPlanAsync(price: 40_000);
        var order = await CheckoutAsync(a.Client, key);

        var root = await SuperAdminAsync();
        var plan = (await Json(await root.GetAsync("/api/platform/plans"))).EnumerateArray().First(p => p.GetProperty("key").GetString() == key);
        var upd = await root.PutAsJsonAsync($"/api/platform/plans/{plan.GetProperty("id").GetInt32()}", new
        {
            key, name = "Uji", description = "", priceIdr = 90_000, durationDays = 30, maxInvitations = 1, maxGuestsPerInvitation = 2,
            maxPhotosPerInvitation = 1, allowPremiumTemplates = false, active = false, sortOrder = 50
        });
        Assert.Equal(HttpStatusCode.OK, upd.StatusCode);

        var fresh = await Json(await a.Client.GetAsync($"/api/app/billing/orders/{order.GetProperty("id").GetInt32()}"));
        Assert.Equal(price, fresh.GetProperty("amountIdr").GetInt64());
        Assert.Equal(HttpStatusCode.NotFound, (await a.Client.PostAsJsonAsync("/api/app/billing/checkout", new { planKey = key })).StatusCode);
    }

    [Fact]
    public async Task RevenueReport_AndCsvExport_ReflectPaidOrders()
    {
        var root = await SuperAdminAsync();
        var before = await Json(await root.GetAsync("/api/platform/reports/revenue"));

        var a = await RegisterAsync();
        var (key, price) = await NewPlanAsync(price: 123_000);
        await BuyAsync(a.Client, key);

        var after = await Json(await root.GetAsync("/api/platform/reports/revenue"));
        Assert.Equal(before.GetProperty("paidOrders").GetInt32() + 1, after.GetProperty("paidOrders").GetInt32());
        Assert.Equal(before.GetProperty("revenueIdr").GetInt64() + price, after.GetProperty("revenueIdr").GetInt64());
        Assert.Contains(after.GetProperty("byPlan").EnumerateArray(), p => p.GetProperty("key").GetString() == key);

        var list = await Json(await root.GetAsync("/api/platform/orders?status=Paid&pageSize=100"));
        Assert.True(list.GetProperty("total").GetInt32() >= 1);

        var csv = await root.GetAsync("/api/platform/orders/export.csv?status=Paid");
        Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        Assert.Contains("text/csv", csv.Content.Headers.ContentType!.ToString());
        Assert.Contains("Invoice,Tenant,Paket", await csv.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("+SUM(A1)", "'+SUM(A1)")]
    [InlineData("@cmd", "'@cmd")]
    [InlineData("Toko, Jaya", "\"Toko, Jaya\"")]
    [InlineData("Biasa", "Biasa")]
    public void Csv_NeutralisesSpreadsheetFormulas(string input, string expected) =>
        Assert.Equal(expected, PlatformBillingController.Csv(input));

    // ---------- Penyedia ----------

    private sealed class FakeEnv(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "t";
        public string ContentRootPath { get; set; } = "/";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    [Fact]
    public void MockProvider_IsRefusedOutsideDevelopment_UnlessExplicitlyAllowed()
    {
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Payments:Provider"] = "mock" }).Build();
        var mock = new MockPaymentProvider(cfg);
        Assert.Throws<InvalidOperationException>(() => new PaymentGateway([mock], cfg, new FakeEnv("Production")));
        Assert.NotNull(new PaymentGateway([mock], cfg, new FakeEnv("Development")).Active);

        var allowed = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["Payments:Provider"] = "mock", ["Payments:AllowMockInProduction"] = "true" }).Build();
        Assert.NotNull(new PaymentGateway([mock], allowed, new FakeEnv("Production")).Active);

        var unknown = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Payments:Provider"] = "xyz" }).Build();
        Assert.Throws<InvalidOperationException>(() => new PaymentGateway([mock], unknown, new FakeEnv("Development")));
    }

    [Fact]
    public void MockProvider_VerifiesSignatureInConstantFormat()
    {
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Payments:Mock:Secret"] = "s" }).Build();
        var mock = new MockPaymentProvider(cfg);
        var (body, sig) = mock.BuildSigned("ref1", PaymentOutcome.Paid, 500, "e1");
        var h = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [MockPaymentProvider.SignatureHeader] = sig };
        var n = mock.ParseNotification(body, h);
        Assert.NotNull(n);
        Assert.Equal(("e1", "ref1", PaymentOutcome.Paid, 500L), (n!.EventId, n.Ref, n.Outcome, n.AmountIdr));

        h[MockPaymentProvider.SignatureHeader] = sig.ToUpperInvariant(); // huruf besar tetap sah (heksadesimal)
        Assert.NotNull(mock.ParseNotification(body, h));
        Assert.Null(mock.ParseNotification("{}", h));
        Assert.Null(mock.ParseNotification("bukan json", new Dictionary<string, string> { [MockPaymentProvider.SignatureHeader] = mock.Sign("bukan json") }));
    }
}
