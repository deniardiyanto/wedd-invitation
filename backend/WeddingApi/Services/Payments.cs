using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Models;

namespace WeddingApi.Services;

public enum PaymentOutcome { Paid, Failed, Expired }

public record PaymentSession(string Ref, string PayUrl);

/// <summary>Notifikasi yang SUDAH diverifikasi tanda tangannya oleh penyedia. Hanya objek ini yang boleh mengubah status pesanan.</summary>
public record PaymentNotification(string EventId, string Ref, PaymentOutcome Outcome, long AmountIdr);

/// <summary>
/// Batas penyedia pembayaran. Penyedia asli (Midtrans, Xendit, dst.) cukup mengimplementasikan ini dan didaftarkan di Program.cs.
/// Logika bisnis (aktivasi langganan, idempotensi, status) ada di PaymentProcessor dan tidak bergantung pada penyedia.
/// </summary>
public interface IPaymentProvider
{
    string Name { get; }
    Task<PaymentSession> CreateChargeAsync(PaymentOrder order, CancellationToken ct);
    /// <summary>Memeriksa tanda tangan lalu mengurai isi. Mengembalikan null bila tanda tangan salah atau isi tidak valid.</summary>
    PaymentNotification? ParseNotification(string body, IReadOnlyDictionary<string, string> headers);
}

/// <summary>
/// Penyedia tiruan untuk pengembangan/uji: halaman bayar ada di frontend dan "pembayaran" dikirim sebagai notifikasi
/// bertanda tangan HMAC lewat jalur verifikasi yang sama dengan penyedia asli. TIDAK boleh dipakai di produksi.
/// </summary>
public sealed class MockPaymentProvider : IPaymentProvider
{
    public const string SignatureHeader = "x-mock-signature";
    private readonly byte[] _secret;

    public MockPaymentProvider(IConfiguration config)
    {
        var s = config["Payments:Mock:Secret"];
        // Tanpa konfigurasi: rahasia acak per proses (cukup untuk simulasi di dalam proses yang sama).
        _secret = string.IsNullOrWhiteSpace(s) ? RandomNumberGenerator.GetBytes(32) : Encoding.UTF8.GetBytes(s);
    }

    public string Name => "mock";

    public Task<PaymentSession> CreateChargeAsync(PaymentOrder order, CancellationToken ct)
    {
        var reference = "mock_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
        return Task.FromResult(new PaymentSession(reference, $"/app/bayar/{order.Id}"));
    }

    public string Sign(string body) => Convert.ToHexString(HMACSHA256.HashData(_secret, Encoding.UTF8.GetBytes(body))).ToLowerInvariant();

    public (string Body, string Signature) BuildSigned(string reference, PaymentOutcome outcome, long amount, string? eventId = null)
    {
        var body = JsonSerializer.Serialize(new
        {
            eventId = eventId ?? "evt_" + Guid.NewGuid().ToString("N"),
            reference,
            status = outcome.ToString().ToLowerInvariant(),
            amount
        });
        return (body, Sign(body));
    }

    public PaymentNotification? ParseNotification(string body, IReadOnlyDictionary<string, string> headers)
    {
        if (!headers.TryGetValue(SignatureHeader, out var given) || string.IsNullOrWhiteSpace(given)) return null;
        var expected = Encoding.ASCII.GetBytes(Sign(body));
        var provided = Encoding.ASCII.GetBytes(given.Trim().ToLowerInvariant());
        if (expected.Length != provided.Length || !CryptographicOperations.FixedTimeEquals(expected, provided)) return null;

        try
        {
            using var doc = JsonDocument.Parse(body);
            var r = doc.RootElement;
            var eventId = r.GetProperty("eventId").GetString();
            var reference = r.GetProperty("reference").GetString();
            var status = r.GetProperty("status").GetString();
            var amount = r.GetProperty("amount").GetInt64();
            if (string.IsNullOrWhiteSpace(eventId) || string.IsNullOrWhiteSpace(reference)) return null;
            if (!Enum.TryParse<PaymentOutcome>(status, true, out var outcome)) return null;
            return new PaymentNotification(eventId, reference, outcome, amount);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}

/// <summary>Memilih penyedia aktif dari konfigurasi (Payments:Provider). Penyedia tiruan ditolak di produksi kecuali dinyatakan eksplisit.</summary>
public sealed class PaymentGateway
{
    private readonly Dictionary<string, IPaymentProvider> _providers;
    public IPaymentProvider Active { get; }

    public PaymentGateway(IEnumerable<IPaymentProvider> providers, IConfiguration config, IHostEnvironment env)
    {
        _providers = providers.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        var name = config["Payments:Provider"] is { Length: > 0 } n ? n : "mock";
        if (!_providers.TryGetValue(name, out var active))
            throw new InvalidOperationException($"Payments:Provider '{name}' tidak dikenal. Tersedia: {string.Join(", ", _providers.Keys)}.");
        if (active is MockPaymentProvider && !env.IsDevelopment() && !config.GetValue("Payments:AllowMockInProduction", false))
            throw new InvalidOperationException(
                "Penyedia pembayaran tiruan tidak boleh dipakai di luar Development. Set Payments:Provider ke penyedia asli " +
                "(atau Payments:AllowMockInProduction=true hanya untuk lingkungan demo).");
        Active = active;
    }

    public IPaymentProvider? Find(string name) => _providers.GetValueOrDefault(name);
    public MockPaymentProvider? Mock => Active as MockPaymentProvider;
}

public enum WebhookResult { InvalidSignature, UnknownOrder, Processed, Duplicate, Ignored, Rejected }

/// <summary>
/// Satu-satunya jalur yang mengubah status pesanan dan mengaktifkan langganan.
/// Urutan: verifikasi tanda tangan → idempotensi → cocokkan pesanan → cocokkan nominal → transisi status yang sah → aktifkan.
/// </summary>
public class PaymentProcessor(AppDbContext db, PaymentGateway gateway, AuditService audit, ILogger<PaymentProcessor> logger)
{
    public async Task<WebhookResult> HandleAsync(string providerName, string body, IReadOnlyDictionary<string, string> headers, CancellationToken ct)
    {
        var provider = gateway.Find(providerName);
        var n = provider?.ParseNotification(body, headers);
        if (provider is null || n is null)
        {
            logger.LogWarning("Webhook pembayaran ditolak: tanda tangan/isi tidak valid (provider {Provider}).", providerName);
            return WebhookResult.InvalidSignature;
        }

        if (await db.PaymentEvents.AnyAsync(e => e.Provider == provider.Name && e.EventId == n.EventId, ct))
            return WebhookResult.Duplicate;

        var order = await db.Orders.Include(o => o.Plan)
            .FirstOrDefaultAsync(o => o.Provider == provider.Name && o.ProviderRef == n.Ref, ct);

        var result = Decide(order, n);
        if (result == WebhookResult.Processed && order is not null) await ApplyAsync(order, n, ct);

        db.PaymentEvents.Add(new PaymentEvent { Provider = provider.Name, EventId = n.EventId, OrderId = order?.Id, Result = result.ToString() });
        if (order is not null)
            audit.Log($"payment.{result.ToString().ToLowerInvariant()}", nameof(PaymentOrder), order.Id,
                $"{order.InvoiceNo} {n.Outcome} Rp{n.AmountIdr}", order.TenantId);

        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException e)
        {
            logger.LogWarning(e, "Penyimpanan notifikasi pembayaran gagal (kemungkinan duplikat bersamaan).");
            // Dua notifikasi identik tiba bersamaan: yang kedua kalah di indeks unik (Provider, EventId) dan seluruh perubahannya dibatalkan.
            return WebhookResult.Duplicate;
        }
        return result;
    }

    private static WebhookResult Decide(PaymentOrder? order, PaymentNotification n)
    {
        if (order is null) return WebhookResult.UnknownOrder;
        if (n.AmountIdr != order.AmountIdr) return WebhookResult.Rejected;
        // Hanya Pending yang boleh berubah. Pesanan Paid/Failed/Expired tidak dibuka kembali oleh notifikasi susulan.
        return order.Status == OrderStatus.Pending ? WebhookResult.Processed : WebhookResult.Ignored;
    }

    private async Task ApplyAsync(PaymentOrder order, PaymentNotification n, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        switch (n.Outcome)
        {
            case PaymentOutcome.Paid:
                order.Status = OrderStatus.Paid;
                order.PaidAt = now;
                await ActivateAsync(order, now, ct);
                break;
            case PaymentOutcome.Failed: order.Status = OrderStatus.Failed; break;
            case PaymentOutcome.Expired: order.Status = OrderStatus.Expired; break;
        }
    }

    /// <summary>
    /// Paket sama yang masih aktif: diperpanjang (EndsAt ditambah). Paket berbeda: yang lama diakhiri sekarang, yang baru mulai sekarang
    /// (tanpa prorata). Tidak ada langganan ganda yang aktif bersamaan.
    /// </summary>
    private async Task ActivateAsync(PaymentOrder order, DateTime now, CancellationToken ct)
    {
        var plan = order.Plan!;
        var active = await db.Subscriptions
            .Where(s => s.TenantId == order.TenantId && s.Status == SubscriptionStatus.Active).ToListAsync(ct);

        var same = active.FirstOrDefault(s => s.PlanId == plan.Id && (s.EndsAt == null || s.EndsAt > now));
        if (same is not null && same.EndsAt is not null && plan.DurationDays > 0)
        {
            same.EndsAt = same.EndsAt.Value.AddDays(plan.DurationDays);
            return;
        }

        foreach (var s in active) { s.Status = SubscriptionStatus.Ended; if (s.EndsAt is null || s.EndsAt > now) s.EndsAt = now; }
        db.Subscriptions.Add(new Subscription
        {
            TenantId = order.TenantId, PlanId = plan.Id, Status = SubscriptionStatus.Active, StartsAt = now,
            EndsAt = plan.DurationDays > 0 ? now.AddDays(plan.DurationDays) : null, OrderId = order.Id
        });
    }
}
