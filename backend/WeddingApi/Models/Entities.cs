namespace WeddingApi.Models;

public enum WishStatus { Pending = 0, Approved = 1, Hidden = 2 }
public enum TenantStatus { Active = 0, Suspended = 1 }
public enum InvitationStatus { Draft = 0, Published = 1, Disabled = 2, Archived = 3 }
/// <summary>Status katalog (template/tema). Archived: tidak bisa dipilih baru, undangan lama tetap jalan.</summary>
public enum CatalogStatus { Active = 0, Archived = 1 }
/// <summary>Retired: versi tidak bisa dipilih lagi, tetapi undangan yang sudah memakainya tidak terganggu.</summary>
public enum TemplateVersionStatus { Published = 0, Retired = 1 }

public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string CustomerAdmin = "CustomerAdmin";
}

public static class MembershipRoles
{
    public const string Owner = "Owner";
}

/// <summary>Data milik satu customer (tenant). Dipaksa oleh query filter dan guard SaveChanges di AppDbContext.</summary>
public interface ITenantOwned
{
    int TenantId { get; set; }
}

/// <summary>Data yang berada di dalam satu undangan (selalu juga milik satu tenant).</summary>
public interface IInvitationOwned : ITenantOwned
{
    int InvitationId { get; set; }
}

// ---------- Platform ----------

public class Tenant
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public TenantStatus Status { get; set; } = TenantStatus.Active;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class AppUser
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    /// <summary>Pengelola platform. Tidak terhubung ke tenant mana pun.</summary>
    public bool IsSuperAdmin { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
}

public class Membership
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public AppUser? User { get; set; }
    public int TenantId { get; set; }
    public Tenant? Tenant { get; set; }
    public string Role { get; set; } = MembershipRoles.Owner;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class AuditLog
{
    public long Id { get; set; }
    public int? TenantId { get; set; }
    public int? UserId { get; set; }
    public string Action { get; set; } = "";
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public string? Detail { get; set; }
    public string? Ip { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

// ---------- Milik tenant ----------

public class Invitation : ITenantOwned
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public Tenant? Tenant { get; set; }
    /// <summary>Alamat publik: /i/{Slug}. Unik di seluruh platform.</summary>
    public string Slug { get; set; } = "";
    public string Title { get; set; } = "";
    public InvitationStatus Status { get; set; } = InvitationStatus.Draft;
    /// <summary>Ucapan baru langsung tampil (true) atau menunggu persetujuan (false).</summary>
    public bool AutoApproveWishes { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PublishedAt { get; set; }
}

/// <summary>Satu baris per undangan: seluruh teks dan media utama.</summary>
public class WeddingSettings : IInvitationOwned
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int InvitationId { get; set; }

    public string BrideName { get; set; } = "";
    public string BrideFullName { get; set; } = "";
    public string BrideParents { get; set; } = "";
    public string? BrideInstagram { get; set; }
    public string? BridePhotoUrl { get; set; }

    public string GroomName { get; set; } = "";
    public string GroomFullName { get; set; } = "";
    public string GroomParents { get; set; } = "";
    public string? GroomInstagram { get; set; }
    public string? GroomPhotoUrl { get; set; }

    public string? CoverPhotoUrl { get; set; }
    public string? ClosingPhotoUrl { get; set; }

    public string OpeningText { get; set; } = "";
    public string QuoteText { get; set; } = "";
    public string? QuoteSource { get; set; }
    public string InviteText { get; set; } = "";
    public string GiftText { get; set; } = "";
    public string PrayerText { get; set; } = "";
    public string? PrayerSource { get; set; }
    public string ClosingText { get; set; } = "";

    public string? MusicUrl { get; set; }
    public string? MusicTitle { get; set; }

    /// <summary>Label zona waktu yang ditampilkan (WIB/WITA/WIT).</summary>
    public string TimeZoneLabel { get; set; } = "WIB";
    /// <summary>Selisih dari UTC dalam menit (WIB = 420, WITA = 480, WIT = 540).</summary>
    public int UtcOffsetMinutes { get; set; } = 420;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class WeddingEvent : IInvitationOwned
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int InvitationId { get; set; }
    public string Title { get; set; } = "";
    public DateOnly EventDate { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public string VenueName { get; set; } = "";
    public string Address { get; set; } = "";
    public string? MapUrl { get; set; }
    public int SortOrder { get; set; }
}

public class StoryItem : IInvitationOwned
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int InvitationId { get; set; }
    public string Title { get; set; } = "";
    public string DateLabel { get; set; } = "";
    public string Body { get; set; } = "";
    public int SortOrder { get; set; }
}

public class Photo : IInvitationOwned
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int InvitationId { get; set; }
    public string Url { get; set; } = "";
    /// <summary>Kunci objek di storage; dipakai saat menghapus file.</summary>
    public string StorageKey { get; set; } = "";
    public string? Caption { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class GiftAccount : IInvitationOwned
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int InvitationId { get; set; }
    public string Bank { get; set; } = "";
    public string AccountNumber { get; set; } = "";
    public string AccountHolder { get; set; } = "";
    public int SortOrder { get; set; }
}

public class Guest : IInvitationOwned
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int InvitationId { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Token acak untuk tautan personal (?g=). Unik per undangan, tidak bisa ditebak.</summary>
    public string Slug { get; set; } = "";
    public string? Phone { get; set; }
    public string? Group { get; set; }
    public int MaxGuests { get; set; } = 2;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Rsvp? Rsvp { get; set; }
}

public class Rsvp : IInvitationOwned
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int InvitationId { get; set; }
    public int? GuestId { get; set; }
    public Guest? Guest { get; set; }
    public string Name { get; set; } = "";
    public bool Attending { get; set; }
    public int GuestCount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class Wish : IInvitationOwned
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int InvitationId { get; set; }
    public int? GuestId { get; set; }
    public Guest? Guest { get; set; }
    public string Name { get; set; } = "";
    public string Message { get; set; } = "";
    public WishStatus Status { get; set; } = WishStatus.Approved;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

// ---------- Katalog platform (global, dikelola Super Admin; bukan milik tenant) ----------

public class Template
{
    public int Id { get; set; }
    /// <summary>Pengenal stabil, mis. "classic".</summary>
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public CatalogStatus Status { get; set; } = CatalogStatus.Active;
    /// <summary>Penanda untuk paket (Fase 3). Belum dibatasi.</summary>
    public bool IsPremium { get; set; }
    public int SortOrder { get; set; }
    public string DefaultThemeKey { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public List<TemplateVersion> Versions { get; set; } = [];
}

/// <summary>Versi template TIDAK BISA diubah setelah dibuat; perubahan = versi baru.</summary>
public class TemplateVersion
{
    public int Id { get; set; }
    public int TemplateId { get; set; }
    public Template? Template { get; set; }
    public int Number { get; set; }
    public TemplateVersionStatus Status { get; set; } = TemplateVersionStatus.Published;
    /// <summary>JSON: daftar bagian (type, variant, required, defaultEnabled). Divalidasi oleh DesignRules.</summary>
    public string DefinitionJson { get; set; } = "{}";
    public string? ChangeNotes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Theme
{
    public int Id { get; set; }
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public CatalogStatus Status { get; set; } = CatalogStatus.Active;
    public bool IsPremium { get; set; }
    public int SortOrder { get; set; }
    /// <summary>JSON token desain (warna hex, kunci font dari daftar putih, enum). Tidak ada CSS/kode bebas.</summary>
    public string TokensJson { get; set; } = "{}";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

// ---------- Desain & terbit per undangan ----------

/// <summary>Pilihan tampilan DRAFT sebuah undangan (satu baris per undangan).</summary>
public class InvitationDesign : IInvitationOwned
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int InvitationId { get; set; }
    public int TemplateVersionId { get; set; }
    public TemplateVersion? TemplateVersion { get; set; }
    public int ThemeId { get; set; }
    public Theme? Theme { get; set; }
    /// <summary>JSON {"colors":{"accent":"#aabbcc"}} — penimpaan warna terbatas, divalidasi.</summary>
    public string OverridesJson { get; set; } = "{}";
    /// <summary>JSON daftar [{type, enabled, title, options}] — pengaturan konten per bagian.</summary>
    public string SectionsJson { get; set; } = "[]";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Salinan beku (snapshot) isi + desain saat diterbitkan. Halaman publik hanya membaca snapshot terbaru,
/// jadi mengedit draft, template, atau tema tidak mengubah undangan yang sedang tayang.
/// </summary>
public class InvitationPublication : IInvitationOwned
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int InvitationId { get; set; }
    public int Number { get; set; }
    public string SnapshotJson { get; set; } = "{}";
    public string ContentHash { get; set; } = "";
    public int TemplateVersionId { get; set; }
    public int TemplateVersionNumber { get; set; }
    public string TemplateKey { get; set; } = "";
    public string ThemeKey { get; set; } = "";
    public DateTime PublishedAt { get; set; } = DateTime.UtcNow;
    public int? PublishedByUserId { get; set; }
}

// ===================== Fase 3a: paket, langganan, transaksi =====================

public enum SubscriptionStatus { Active, Ended }
public enum OrderStatus { Pending, Paid, Failed, Expired }

/// <summary>Paket yang dijual. Batas di sini DIPERIKSA di backend pada setiap aksi terkait (bukan hanya di UI).</summary>
public class Plan
{
    public int Id { get; set; }
    /// <summary>Pengenal stabil. Paket "free" adalah paket bawaan semua tenant tanpa langganan aktif.</summary>
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>Harga dalam Rupiah (bilangan bulat). 0 = gratis.</summary>
    public long PriceIdr { get; set; }
    /// <summary>Lama langganan per pembelian. 0 = tanpa batas waktu (hanya masuk akal untuk paket gratis).</summary>
    public int DurationDays { get; set; }
    public int MaxInvitations { get; set; }
    public int MaxGuestsPerInvitation { get; set; }
    public int MaxPhotosPerInvitation { get; set; }
    public bool AllowPremiumTemplates { get; set; }
    public bool Active { get; set; } = true;
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Satu baris = satu periode langganan tenant. Paket efektif = langganan Active yang belum lewat EndsAt, selain itu "free".</summary>
public class Subscription : ITenantOwned
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int PlanId { get; set; }
    public Plan? Plan { get; set; }
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Active;
    public DateTime StartsAt { get; set; } = DateTime.UtcNow;
    public DateTime? EndsAt { get; set; }
    public int? OrderId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Pesanan/transaksi. Status HANYA berubah lewat notifikasi penyedia yang lolos verifikasi tanda tangan di backend.</summary>
public class PaymentOrder : ITenantOwned
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public string InvoiceNo { get; set; } = "";
    public int PlanId { get; set; }
    public Plan? Plan { get; set; }
    /// <summary>Harga saat pesanan dibuat (perubahan harga paket tidak memengaruhi pesanan berjalan).</summary>
    public long AmountIdr { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public string Provider { get; set; } = "";
    public string? ProviderRef { get; set; }
    public string? PayUrl { get; set; }
    public int? CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? PaidAt { get; set; }
}

/// <summary>Catatan notifikasi yang sudah diproses: kunci unik (Provider, EventId) membuat webhook aman dikirim ulang.</summary>
public class PaymentEvent
{
    public int Id { get; set; }
    public string Provider { get; set; } = "";
    public string EventId { get; set; } = "";
    public int? OrderId { get; set; }
    public string Result { get; set; } = "";
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
}
