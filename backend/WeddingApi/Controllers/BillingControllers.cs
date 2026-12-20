using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using WeddingApi.Data;
using WeddingApi.Dtos;
using WeddingApi.Models;
using WeddingApi.Services;

namespace WeddingApi.Controllers;

internal static class BillingMap
{
    public static PlanDto ToDto(Plan p) => new(
        p.Id, p.Key, p.Name, p.Description, p.PriceIdr, p.DurationDays,
        p.MaxInvitations, p.MaxGuestsPerInvitation, p.MaxPhotosPerInvitation, p.AllowPremiumTemplates, p.Active, p.SortOrder);

    public static OrderDto ToDto(PaymentOrder o) => new(
        o.Id, o.InvoiceNo, o.Plan!.Key, o.Plan.Name, o.AmountIdr, o.Status, o.CreatedAt, o.ExpiresAt, o.PaidAt, o.Provider,
        o.Status == OrderStatus.Pending ? o.PayUrl : null);
}

/// <summary>Daftar paket untuk halaman harga (publik, hanya paket aktif).</summary>
[ApiController]
[Route("api/public/plans")]
[ServiceFilter(typeof(BypassScopeFilter))]
public class PublicPlansController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<PlanDto>> List(CancellationToken ct) =>
        (await db.Plans.AsNoTracking().Where(p => p.Active).OrderBy(p => p.SortOrder).ThenBy(p => p.Id).ToListAsync(ct))
        .Select(BillingMap.ToDto).ToList();
}

/// <summary>Tagihan milik tenant yang sedang login. Semua query otomatis dibatasi tenant (query filter + TenantScopeFilter).</summary>
[Route("api/app/billing")]
public class AppBillingController(
    AppDbContext db, TenantScope scope, AuditService audit, PlanService plans, PaymentGateway gateway, PaymentProcessor processor,
    IConfiguration config)
    : TenantControllerBase(db, scope)
{
    private int? UserId => int.TryParse(User.FindFirst("sub")?.Value, out var id) ? id : null;

    [HttpGet("plans")]
    public async Task<IReadOnlyList<PlanDto>> Plans(CancellationToken ct) =>
        (await Db.Plans.AsNoTracking().Where(p => p.Active).OrderBy(p => p.SortOrder).ThenBy(p => p.Id).ToListAsync(ct))
        .Select(BillingMap.ToDto).ToList();

    [HttpGet]
    public async Task<BillingDto> Summary(CancellationToken ct)
    {
        var eff = await plans.GetEffectiveAsync(TenantId, ct);
        var used = await Db.Invitations.CountAsync(i => i.Status != InvitationStatus.Archived, ct);
        return new BillingDto(BillingMap.ToDto(eff.Plan), eff.IsFree, eff.Subscription?.StartsAt, eff.Subscription?.EndsAt,
            used, gateway.Active.Name, gateway.Mock is not null);
    }

    [HttpGet("orders")]
    public async Task<IReadOnlyList<OrderDto>> Orders(CancellationToken ct)
    {
        await ExpireStaleAsync(ct);
        return (await Db.Orders.AsNoTracking().Include(o => o.Plan).OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).Take(100).ToListAsync(ct))
            .Select(BillingMap.ToDto).ToList();
    }

    [HttpGet("orders/{id:int}")]
    public async Task<ActionResult<OrderDto>> GetOrder(int id, CancellationToken ct)
    {
        await ExpireStaleAsync(ct);
        var o = await Db.Orders.AsNoTracking().Include(x => x.Plan).FirstOrDefaultAsync(x => x.Id == id, ct);
        return o is null ? Fail(404, "Pesanan tidak ditemukan.") : BillingMap.ToDto(o);
    }

    /// <summary>Membuat pesanan. Harga diambil dari paket di server; nominal dari klien tidak pernah dipercaya.</summary>
    [HttpPost("checkout")]
    public async Task<ActionResult<OrderDto>> Checkout([FromBody] CheckoutInput input, CancellationToken ct)
    {
        var plan = await Db.Plans.FirstOrDefaultAsync(p => p.Key == input.PlanKey.Trim().ToLowerInvariant() && p.Active, ct);
        if (plan is null) return Fail(404, "Paket tidak tersedia.");
        if (plan.PriceIdr <= 0) return Fail(409, "Paket gratis tidak perlu dibayar.");
        if (plan.DurationDays <= 0) return Fail(409, "Paket ini belum dapat dibeli.");

        await ExpireStaleAsync(ct);

        // Pesanan tertunda yang masih berlaku dipakai ulang agar tidak menumpuk.
        var existing = await Db.Orders.Include(o => o.Plan)
            .FirstOrDefaultAsync(o => o.PlanId == plan.Id && o.Status == OrderStatus.Pending && o.ExpiresAt > DateTime.UtcNow, ct);
        if (existing is not null && existing.AmountIdr == plan.PriceIdr) return BillingMap.ToDto(existing);

        var ttl = Math.Clamp(config.GetValue("Payments:OrderTtlMinutes", 1440), 5, 10_080);
        var now = DateTime.UtcNow;
        var order = new PaymentOrder
        {
            TenantId = TenantId, PlanId = plan.Id, Plan = plan, AmountIdr = plan.PriceIdr, Status = OrderStatus.Pending,
            Provider = gateway.Active.Name, CreatedByUserId = UserId, CreatedAt = now, ExpiresAt = now.AddMinutes(ttl),
            InvoiceNo = $"INV-{now:yyyyMMdd}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(4))}"
        };
        Db.Orders.Add(order);
        await Db.SaveChangesAsync(ct); // Id dibutuhkan penyedia untuk membuat tautan bayar.

        var session = await gateway.Active.CreateChargeAsync(order, ct);
        order.ProviderRef = session.Ref;
        order.PayUrl = session.PayUrl;
        audit.Log("order.create", nameof(PaymentOrder), order.Id, $"{order.InvoiceNo} {plan.Key} Rp{order.AmountIdr}");
        await Db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, BillingMap.ToDto(order));
    }

    /// <summary>
    /// Hanya penyedia tiruan: mengirim notifikasi bertanda tangan melalui jalur verifikasi yang sama dengan webhook asli.
    /// Status tidak diubah langsung di sini. Penyedia asli menjawab 404 untuk endpoint ini.
    /// </summary>
    [HttpPost("orders/{id:int}/simulate")]
    public async Task<ActionResult<OrderDto>> Simulate(int id, [FromBody] SimulateInput input, CancellationToken ct)
    {
        var mock = gateway.Mock;
        if (mock is null) return NotFound();
        var order = await Db.Orders.Include(o => o.Plan).FirstOrDefaultAsync(o => o.Id == id, ct);
        if (order is null || order.ProviderRef is null) return Fail(404, "Pesanan tidak ditemukan.");

        var outcome = Enum.Parse<PaymentOutcome>(input.Outcome, true);
        var (body, signature) = mock.BuildSigned(order.ProviderRef, outcome, order.AmountIdr);
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [MockPaymentProvider.SignatureHeader] = signature };
        var result = await processor.HandleAsync(mock.Name, body, headers, ct);
        if (result is WebhookResult.InvalidSignature or WebhookResult.Rejected) return Fail(400, "Notifikasi pembayaran ditolak.");

        Db.ChangeTracker.Clear();
        var fresh = await Db.Orders.AsNoTracking().Include(o => o.Plan).FirstAsync(o => o.Id == id, ct);
        return BillingMap.ToDto(fresh);
    }

    private async Task ExpireStaleAsync(CancellationToken ct)
    {
        var stale = await Db.Orders.Where(o => o.Status == OrderStatus.Pending && o.ExpiresAt <= DateTime.UtcNow).ToListAsync(ct);
        if (stale.Count == 0) return;
        foreach (var o in stale) o.Status = OrderStatus.Expired;
        await Db.SaveChangesAsync(ct);
    }
}

/// <summary>
/// Penerima notifikasi pembayaran dari penyedia. Anonim, TETAPI tidak mempercayai apa pun sebelum tanda tangan terverifikasi.
/// Mengembalikan 200 untuk duplikat/diabaikan agar penyedia berhenti mengulang, 400 untuk tanda tangan salah.
/// </summary>
[ApiController]
[Route("api/payments/webhook")]
[ServiceFilter(typeof(BypassScopeFilter))]
public class PaymentWebhookController(PaymentProcessor processor) : ControllerBase
{
    [HttpPost("{provider}")]
    [RequestSizeLimit(64_000)]
    public async Task<IActionResult> Receive(string provider, CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var body = await reader.ReadToEndAsync(ct);
        var headers = Request.Headers.ToDictionary(h => h.Key, h => h.Value.ToString(), StringComparer.OrdinalIgnoreCase);

        var result = await processor.HandleAsync(provider, body, headers, ct);
        return result switch
        {
            WebhookResult.InvalidSignature => BadRequest(new { title = "Tanda tangan tidak valid." }),
            WebhookResult.Rejected => UnprocessableEntity(new { title = "Notifikasi ditolak." }),
            _ => Ok(new { result = result.ToString() })
        };
    }
}

/// <summary>Paket, transaksi, dan laporan untuk Super Admin.</summary>
[Route("api/platform")]
public class PlatformBillingController(AppDbContext db, AuditService audit) : PlatformControllerBase(db)
{
    private ActionResult Fail(int status, string title) =>
        new ObjectResult(new ProblemDetails { Status = status, Title = title }) { StatusCode = status };

    // ---------- Paket ----------

    [HttpGet("plans")]
    public async Task<IReadOnlyList<PlanDto>> Plans(CancellationToken ct) =>
        (await Db.Plans.AsNoTracking().OrderBy(p => p.SortOrder).ThenBy(p => p.Id).ToListAsync(ct)).Select(BillingMap.ToDto).ToList();

    [HttpPost("plans")]
    public async Task<ActionResult<PlanDto>> CreatePlan([FromBody] PlanInput input, CancellationToken ct)
    {
        var key = input.Key.Trim().ToLowerInvariant();
        if (await Db.Plans.AnyAsync(p => p.Key == key, ct)) return Fail(409, "Kunci paket sudah dipakai.");
        if (Validate(input, key) is { } error) return error;
        var p = new Plan { Key = key };
        Apply(p, input);
        Db.Plans.Add(p);
        audit.Log("plan.create", nameof(Plan), key);
        await Db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, BillingMap.ToDto(p));
    }

    /// <summary>Kunci tidak bisa diubah. Perubahan harga/batas berlaku untuk pembelian dan pemeriksaan berikutnya, bukan pesanan yang sudah dibuat.</summary>
    [HttpPut("plans/{id:int}")]
    public async Task<ActionResult<PlanDto>> UpdatePlan(int id, [FromBody] PlanInput input, CancellationToken ct)
    {
        var p = await Db.Plans.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return Fail(404, "Paket tidak ditemukan.");
        if (!string.Equals(input.Key.Trim(), p.Key, StringComparison.OrdinalIgnoreCase)) return Fail(409, "Kunci paket tidak dapat diubah.");
        if (Validate(input, p.Key) is { } error) return error;
        Apply(p, input);
        p.UpdatedAt = DateTime.UtcNow;
        audit.Log("plan.update", nameof(Plan), p.Key);
        await Db.SaveChangesAsync(ct);
        return BillingMap.ToDto(p);
    }

    private ActionResult? Validate(PlanInput i, string key)
    {
        if (key == PlanService.FreeKey)
        {
            if (i.PriceIdr != 0) return Fail(409, "Paket \"free\" harus gratis.");
            if (!i.Active) return Fail(409, "Paket \"free\" tidak boleh dinonaktifkan; ia menjadi paket bawaan semua tenant.");
        }
        else if (i.PriceIdr > 0 && i.DurationDays <= 0) return Fail(409, "Paket berbayar wajib punya lama langganan (hari).");
        return null;
    }

    private static void Apply(Plan p, PlanInput i)
    {
        p.Name = i.Name.Trim(); p.Description = i.Description.Trim(); p.PriceIdr = i.PriceIdr; p.DurationDays = i.DurationDays;
        p.MaxInvitations = i.MaxInvitations; p.MaxGuestsPerInvitation = i.MaxGuestsPerInvitation; p.MaxPhotosPerInvitation = i.MaxPhotosPerInvitation;
        p.AllowPremiumTemplates = i.AllowPremiumTemplates; p.Active = i.Active; p.SortOrder = i.SortOrder;
    }

    // ---------- Transaksi ----------

    private IQueryable<PaymentOrder> OrderQuery(OrderStatus? status, string? search)
    {
        var q = Db.Orders.AsNoTracking().AsQueryable();
        if (status is not null) q = q.Where(o => o.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(o => o.InvoiceNo.ToLower().Contains(s) || Db.Tenants.Any(t => t.Id == o.TenantId && t.Name.ToLower().Contains(s)));
        }
        return q;
    }

    [HttpGet("orders")]
    public async Task<PagedResult<PlatformOrderDto>> Orders(
        [FromQuery] OrderStatus? status, [FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var q = OrderQuery(status, search);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(o => new PlatformOrderDto(o.Id, o.InvoiceNo, o.TenantId, Db.Tenants.Where(t => t.Id == o.TenantId).Select(t => t.Name).FirstOrDefault() ?? "",
                o.Plan!.Key, o.Plan.Name, o.AmountIdr, o.Status, o.CreatedAt, o.PaidAt, o.Provider))
            .ToListAsync(ct);
        return new PagedResult<PlatformOrderDto>(items, total, page, pageSize);
    }

    /// <summary>Ekspor CSV. Sel yang diawali = + - @ diberi apostrof agar tidak dieksekusi sebagai rumus di spreadsheet.</summary>
    [HttpGet("orders/export.csv")]
    public async Task<IActionResult> ExportCsv([FromQuery] OrderStatus? status, CancellationToken ct)
    {
        var rows = await OrderQuery(status, null).OrderByDescending(o => o.CreatedAt).Take(5000)
            .Select(o => new { o.InvoiceNo, Tenant = Db.Tenants.Where(t => t.Id == o.TenantId).Select(t => t.Name).FirstOrDefault(), Plan = o.Plan!.Name,
                o.AmountIdr, o.Status, o.CreatedAt, o.PaidAt, o.Provider })
            .ToListAsync(ct);
        var sb = new StringBuilder("Invoice,Tenant,Paket,Nominal (IDR),Status,Dibuat (UTC),Dibayar (UTC),Penyedia\n");
        foreach (var r in rows)
            sb.AppendJoin(',', Csv(r.InvoiceNo), Csv(r.Tenant), Csv(r.Plan), r.AmountIdr.ToString(CultureInfo.InvariantCulture), r.Status,
                r.CreatedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                r.PaidAt?.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "", Csv(r.Provider)).Append('\n');
        return File(new UTF8Encoding(true).GetBytes(sb.ToString()), "text/csv; charset=utf-8", $"transaksi-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    public static string Csv(string? v)
    {
        v ??= "";
        if (v.Length > 0 && "=+-@\t\r".Contains(v[0])) v = "'" + v;
        return v.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    }

    // ---------- Laporan ----------

    [HttpGet("reports/revenue")]
    public async Task<RevenueReportDto> Revenue(CancellationToken ct)
    {
        var paid = await Db.Orders.AsNoTracking().Where(o => o.Status == OrderStatus.Paid)
            .Select(o => new { o.AmountIdr, o.PaidAt, o.CreatedAt, o.Plan!.Key, o.Plan.Name }).ToListAsync(ct);
        var counts = await Db.Orders.AsNoTracking().GroupBy(o => o.Status).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
        var now = DateTime.UtcNow;
        var active = await Db.Subscriptions.AsNoTracking()
            .CountAsync(s => s.Status == SubscriptionStatus.Active && s.StartsAt <= now && (s.EndsAt == null || s.EndsAt > now), ct);

        var byPlan = paid.GroupBy(x => (x.Key, x.Name)).Select(g => new PlanRevenueDto(g.Key.Key, g.Key.Name, g.Count(), g.Sum(x => x.AmountIdr)))
            .OrderByDescending(x => x.RevenueIdr).ToList();
        var byMonth = paid.GroupBy(x => (x.PaidAt ?? x.CreatedAt).ToString("yyyy-MM", CultureInfo.InvariantCulture))
            .Select(g => new MonthRevenueDto(g.Key, g.Count(), g.Sum(x => x.AmountIdr))).OrderBy(x => x.Month).TakeLast(12).ToList();

        return new RevenueReportDto(paid.Sum(x => x.AmountIdr), paid.Count, counts.GetValueOrDefault(OrderStatus.Pending),
            counts.GetValueOrDefault(OrderStatus.Failed), counts.GetValueOrDefault(OrderStatus.Expired), active, byPlan, byMonth);
    }
}
