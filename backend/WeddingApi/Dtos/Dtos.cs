using WeddingApi.Services;
using System.ComponentModel.DataAnnotations;
using WeddingApi.Models;

namespace WeddingApi.Dtos;

/// <summary>
/// Validasi URL: hanya http/https (atau path relatif yang diawali "/" bila diizinkan).
/// Menolak skema berbahaya seperti javascript: yang dapat memicu XSS saat dipakai sebagai href.
/// Nilai kosong dianggap valid.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class HttpUrlAttribute(bool allowRelative = false) : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null) return ValidationResult.Success;
        if (value is not string s) return new ValidationResult("URL tidak valid.");
        s = s.Trim();
        if (s.Length == 0) return ValidationResult.Success;
        if (allowRelative && s.StartsWith('/') && !s.StartsWith("//")) return ValidationResult.Success;
        if (Uri.TryCreate(s, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            return ValidationResult.Success;
        return new ValidationResult("URL harus diawali http:// atau https://.");
    }
}

// ---------- Pengaturan undangan ----------

public class SettingsDto
{
    [Required, StringLength(40)] public string BrideName { get; set; } = "";
    [Required, StringLength(100)] public string BrideFullName { get; set; } = "";
    [StringLength(200)] public string BrideParents { get; set; } = "";
    [StringLength(60)] public string? BrideInstagram { get; set; }
    [HttpUrl(true), StringLength(600)] public string? BridePhotoUrl { get; set; }

    [Required, StringLength(40)] public string GroomName { get; set; } = "";
    [Required, StringLength(100)] public string GroomFullName { get; set; } = "";
    [StringLength(200)] public string GroomParents { get; set; } = "";
    [StringLength(60)] public string? GroomInstagram { get; set; }
    [HttpUrl(true), StringLength(600)] public string? GroomPhotoUrl { get; set; }

    [HttpUrl(true), StringLength(600)] public string? CoverPhotoUrl { get; set; }
    [HttpUrl(true), StringLength(600)] public string? ClosingPhotoUrl { get; set; }

    [StringLength(600)] public string OpeningText { get; set; } = "";
    [StringLength(800)] public string QuoteText { get; set; } = "";
    [StringLength(120)] public string? QuoteSource { get; set; }
    [StringLength(800)] public string InviteText { get; set; } = "";
    [StringLength(600)] public string GiftText { get; set; } = "";
    [StringLength(800)] public string PrayerText { get; set; } = "";
    [StringLength(120)] public string? PrayerSource { get; set; }
    [StringLength(800)] public string ClosingText { get; set; } = "";

    [HttpUrl(true), StringLength(600)] public string? MusicUrl { get; set; }
    [StringLength(120)] public string? MusicTitle { get; set; }

    [Required, StringLength(10)] public string TimeZoneLabel { get; set; } = "WIB";
    [Range(-720, 840)] public int UtcOffsetMinutes { get; set; } = 420;

    public DateTime? UpdatedAt { get; set; }

    private static string? N(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    private static string T(string? s) => s?.Trim() ?? "";

    public static SettingsDto From(WeddingSettings s) => new()
    {
        BrideName = s.BrideName, BrideFullName = s.BrideFullName, BrideParents = s.BrideParents,
        BrideInstagram = s.BrideInstagram, BridePhotoUrl = s.BridePhotoUrl,
        GroomName = s.GroomName, GroomFullName = s.GroomFullName, GroomParents = s.GroomParents,
        GroomInstagram = s.GroomInstagram, GroomPhotoUrl = s.GroomPhotoUrl,
        CoverPhotoUrl = s.CoverPhotoUrl, ClosingPhotoUrl = s.ClosingPhotoUrl,
        OpeningText = s.OpeningText, QuoteText = s.QuoteText, QuoteSource = s.QuoteSource,
        InviteText = s.InviteText, GiftText = s.GiftText, PrayerText = s.PrayerText,
        PrayerSource = s.PrayerSource, ClosingText = s.ClosingText,
        MusicUrl = s.MusicUrl, MusicTitle = s.MusicTitle,
        TimeZoneLabel = s.TimeZoneLabel, UtcOffsetMinutes = s.UtcOffsetMinutes,
        UpdatedAt = s.UpdatedAt
    };

    public void ApplyTo(WeddingSettings s)
    {
        s.BrideName = T(BrideName); s.BrideFullName = T(BrideFullName); s.BrideParents = T(BrideParents);
        s.BrideInstagram = N(BrideInstagram); s.BridePhotoUrl = N(BridePhotoUrl);
        s.GroomName = T(GroomName); s.GroomFullName = T(GroomFullName); s.GroomParents = T(GroomParents);
        s.GroomInstagram = N(GroomInstagram); s.GroomPhotoUrl = N(GroomPhotoUrl);
        s.CoverPhotoUrl = N(CoverPhotoUrl); s.ClosingPhotoUrl = N(ClosingPhotoUrl);
        s.OpeningText = T(OpeningText); s.QuoteText = T(QuoteText); s.QuoteSource = N(QuoteSource);
        s.InviteText = T(InviteText); s.GiftText = T(GiftText); s.PrayerText = T(PrayerText);
        s.PrayerSource = N(PrayerSource); s.ClosingText = T(ClosingText);
        s.MusicUrl = N(MusicUrl); s.MusicTitle = N(MusicTitle);
        s.TimeZoneLabel = T(TimeZoneLabel); s.UtcOffsetMinutes = UtcOffsetMinutes;
        s.UpdatedAt = DateTime.UtcNow;
    }
}

// ---------- Acara ----------

public record EventDto(
    int Id, string Title, string EventDate, string StartTime, string? EndTime,
    string VenueName, string Address, string? MapUrl,
    DateTime StartsAtUtc, DateTime? EndsAtUtc, int SortOrder);

public class EventInput
{
    [Required, StringLength(100)] public string Title { get; set; } = "";
    [Required, RegularExpression(@"^\d{4}-\d{2}-\d{2}$", ErrorMessage = "Format tanggal harus YYYY-MM-DD.")]
    public string EventDate { get; set; } = "";
    [Required, RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Format jam harus HH:mm.")]
    public string StartTime { get; set; } = "";
    [RegularExpression(@"^(([01]\d|2[0-3]):[0-5]\d)?$", ErrorMessage = "Format jam harus HH:mm.")]
    public string? EndTime { get; set; }
    [Required, StringLength(150)] public string VenueName { get; set; } = "";
    [Required, StringLength(400)] public string Address { get; set; } = "";
    [HttpUrl, StringLength(500)] public string? MapUrl { get; set; }
    [Range(0, 1000)] public int SortOrder { get; set; }
}

// ---------- Cerita, galeri, hadiah ----------

public record StoryDto(int Id, string Title, string DateLabel, string Body, int SortOrder);

public class StoryInput
{
    [Required, StringLength(100)] public string Title { get; set; } = "";
    [StringLength(60)] public string DateLabel { get; set; } = "";
    [Required, StringLength(1200)] public string Body { get; set; } = "";
    [Range(0, 1000)] public int SortOrder { get; set; }
}

public record PhotoDto(int Id, string Url, string? Caption, int SortOrder);

public class PhotoCaptionInput
{
    [StringLength(200)] public string? Caption { get; set; }
}

public class ReorderInput
{
    [Required, MinLength(1), MaxLength(500)] public int[] Ids { get; set; } = [];
}

public record GiftDto(int Id, string Bank, string AccountNumber, string AccountHolder, int SortOrder);

public class GiftInput
{
    [Required, StringLength(60)] public string Bank { get; set; } = "";
    [Required, StringLength(40), RegularExpression(@"^[0-9A-Za-z \-]{3,40}$", ErrorMessage = "Nomor rekening tidak valid.")]
    public string AccountNumber { get; set; } = "";
    [Required, StringLength(100)] public string AccountHolder { get; set; } = "";
    [Range(0, 1000)] public int SortOrder { get; set; }
}

// ---------- Tamu & RSVP ----------

public record GuestPublicDto(string Name, int MaxGuests, bool Responded, bool? Attending, int? GuestCount);

public record GuestAdminDto(
    int Id, string Name, string Slug, string? Phone, string? Group, int MaxGuests,
    DateTime CreatedAt, bool? Attending, int? GuestCount);

public class GuestInput
{
    [Required, StringLength(100, MinimumLength = 2)] public string Name { get; set; } = "";
    [StringLength(30), RegularExpression(@"^[0-9+\-\s()]*$", ErrorMessage = "Nomor telepon hanya boleh berisi angka, +, -, spasi.")]
    public string? Phone { get; set; }
    [StringLength(60)] public string? Group { get; set; }
    [Range(1, 20)] public int MaxGuests { get; set; } = 2;
}

public class BulkGuestInput
{
    [Required, MinLength(1), MaxLength(500)] public List<GuestInput> Guests { get; set; } = [];
}

public class RsvpRequest
{
    [Required, StringLength(80, MinimumLength = 2)] public string Name { get; set; } = "";
    public bool Attending { get; set; }
    [Range(0, 20)] public int GuestCount { get; set; } = 1;
    [StringLength(500)] public string? Message { get; set; }
    [StringLength(32)] public string? GuestToken { get; set; }
    /// <summary>Honeypot: field tersembunyi, manusia tidak mengisinya.</summary>
    [StringLength(200)] public string? Website { get; set; }
}

public record RsvpAdminDto(int Id, string Name, bool Attending, int GuestCount, int? GuestId, DateTime CreatedAt, DateTime UpdatedAt);

public record WishPublicDto(int Id, string Name, string Message, DateTime CreatedAt);
public record WishAdminDto(int Id, string Name, string Message, WishStatus Status, DateTime CreatedAt);

public class WishStatusInput
{
    [Required] public WishStatus Status { get; set; }
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

// ---------- Auth & dashboard ----------

public class LoginRequest
{
    [Required, EmailAddress, StringLength(200)] public string Email { get; set; } = "";
    [Required, StringLength(200)] public string Password { get; set; } = "";
}

public record LoginResponse(string Token, DateTime ExpiresAt, string Email, string Role, int? TenantId, string? TenantName);

public record MeDto(string Email, string Role, int? TenantId, string? TenantName);

public class RegisterRequest
{
    [Required, StringLength(120, MinimumLength = 2, ErrorMessage = "Nama organisasi 2–120 karakter.")]
    public string TenantName { get; set; } = "";
    [Required, EmailAddress, StringLength(200)] public string Email { get; set; } = "";
    [Required, StringLength(200, MinimumLength = 10, ErrorMessage = "Kata sandi minimal 10 karakter.")]
    public string Password { get; set; } = "";
}

// ---------- Undangan (customer) ----------

public record InvitationSummaryDto(
    int Id, string Slug, string Title, InvitationStatus Status,
    DateTime CreatedAt, DateTime UpdatedAt, DateTime? PublishedAt, int GuestCount);

public record InvitationDetailDto(
    int Id, string Slug, string Title, InvitationStatus Status, bool AutoApproveWishes,
    string PublicPath, DateTime CreatedAt, DateTime UpdatedAt, DateTime? PublishedAt,
    int? PublishedNumber = null, bool HasUnpublishedChanges = false);

public class InvitationCreateInput
{
    [Required, StringLength(120, MinimumLength = 2, ErrorMessage = "Judul 2–120 karakter.")]
    public string Title { get; set; } = "";
    /// <summary>Opsional. Bila kosong, dibuat otomatis dari judul.</summary>
    [StringLength(50)] public string? Slug { get; set; }
}

public class InvitationUpdateInput
{
    [Required, StringLength(120, MinimumLength = 2, ErrorMessage = "Judul 2–120 karakter.")]
    public string Title { get; set; } = "";
    [Required, StringLength(50)] public string Slug { get; set; } = "";
    public bool AutoApproveWishes { get; set; } = true;
}

public class InvitationStatusInput
{
    [Required] public InvitationStatus? Status { get; set; }
}

// ---------- Panel platform (Super Admin) ----------

public record TenantAdminDto(
    int Id, string Name, TenantStatus Status, DateTime CreatedAt,
    string? OwnerEmail, int Invitations, int PublishedInvitations);

public class TenantStatusInput
{
    [Required] public TenantStatus? Status { get; set; }
}

public record PlatformOverviewDto(
    int Tenants, int SuspendedTenants, int Invitations, int PublishedInvitations, int Guests, int Rsvps);

public record AuditLogDto(
    long Id, int? TenantId, int? UserId, string Action, string? EntityType, string? EntityId,
    string? Detail, string? Ip, DateTime CreatedAt);

public class ChangePasswordRequest
{
    [Required, StringLength(200)] public string CurrentPassword { get; set; } = "";
    [Required, StringLength(200, MinimumLength = 10, ErrorMessage = "Kata sandi baru minimal 10 karakter.")]
    public string NewPassword { get; set; } = "";
}

public record DashboardDto(
    int Guests, int GuestsResponded, int RsvpYes, int RsvpNo, int Attendees,
    int WishesApproved, int WishesPending, int WishesHidden, int Photos);

// ---------- Publik ----------

public record InvitationDto(
    SettingsDto Settings,
    IReadOnlyList<EventDto> Events,
    IReadOnlyList<StoryDto> Story,
    IReadOnlyList<PhotoDto> Photos,
    IReadOnlyList<GiftDto> Gifts,
    GuestPublicDto? Guest,
    PublishedDesignDto Design);

/// <summary>Isi beku yang disimpan saat terbit (tanpa data tamu, yang selalu dibaca langsung).</summary>
public record InvitationSnapshot(
    SettingsDto Settings,
    IReadOnlyList<EventDto> Events,
    IReadOnlyList<StoryDto> Story,
    IReadOnlyList<PhotoDto> Photos,
    IReadOnlyList<GiftDto> Gifts,
    PublishedDesignDto Design);

// ---------- Desain, katalog, terbit ----------

public record PublishedSectionDto(string Type, string Variant, string? Title, Dictionary<string, bool> Options);
public record PublishedTemplateDto(string Key, string Name, int Version);
public record PublishedThemeDto(string Key, string Name, ThemeTokens Tokens);
/// <summary>Desain final yang dipakai halaman: hanya bagian aktif, berurutan, dengan token tema yang sudah digabung.</summary>
public record PublishedDesignDto(PublishedTemplateDto Template, PublishedThemeDto Theme, IReadOnlyList<PublishedSectionDto> Sections);

public record CatalogTemplateDto(
    int Id, string Key, string Name, string Description, bool IsPremium, string DefaultThemeKey,
    int VersionId, int Version, IReadOnlyList<SectionDef> Sections);
public record CatalogThemeDto(int Id, string Key, string Name, string Description, bool IsPremium, ThemeTokens Tokens);
public record CatalogDto(IReadOnlyList<CatalogTemplateDto> Templates, IReadOnlyList<CatalogThemeDto> Themes);

public record SectionConfigDto(string Type, string Variant, bool Required, bool Enabled, string? Title, Dictionary<string, bool> Options);

public record DesignDto(
    int TemplateId, string TemplateKey, string TemplateName,
    int TemplateVersionId, int TemplateVersion, int LatestVersionId, int LatestVersion, bool UpdateAvailable,
    string ThemeKey, Dictionary<string, string> ColorOverrides, IReadOnlyList<SectionConfigDto> Sections,
    bool TemplateArchived);

public class SectionConfigInput
{
    [Required, StringLength(20)] public string Type { get; set; } = "";
    public bool Enabled { get; set; } = true;
    [StringLength(60)] public string? Title { get; set; }
    public Dictionary<string, bool> Options { get; set; } = [];
}

public class DesignInput
{
    /// <summary>Versi template yang dipilih. Bila kosong, tetap di versi sekarang.</summary>
    public int? TemplateVersionId { get; set; }
    [Required, StringLength(40)] public string ThemeKey { get; set; } = "";
    public Dictionary<string, string> ColorOverrides { get; set; } = [];
    public List<SectionConfigInput> Sections { get; set; } = [];
}

public record PublicationDto(int Number, DateTime PublishedAt, string TemplateKey, int TemplateVersion, string ThemeKey);

// ---------- Platform: katalog ----------

public record TemplateVersionAdminDto(
    int Id, int Number, TemplateVersionStatus Status, string? ChangeNotes, DateTime CreatedAt,
    IReadOnlyList<SectionDef> Sections, int InUseBy);
public record TemplateAdminDto(
    int Id, string Key, string Name, string Description, CatalogStatus Status, bool IsPremium, int SortOrder,
    string DefaultThemeKey, IReadOnlyList<TemplateVersionAdminDto> Versions);

public class TemplateInput
{
    [Required, StringLength(40, MinimumLength = 2)] public string Key { get; set; } = "";
    [Required, StringLength(80, MinimumLength = 2)] public string Name { get; set; } = "";
    [StringLength(400)] public string Description { get; set; } = "";
    public bool IsPremium { get; set; }
    [Range(0, 1000)] public int SortOrder { get; set; }
    [Required, StringLength(40)] public string DefaultThemeKey { get; set; } = "";
    public CatalogStatus Status { get; set; } = CatalogStatus.Active;
    /// <summary>Hanya dipakai saat membuat template baru: isi versi 1.</summary>
    public List<SectionDef>? Sections { get; set; }
}

public class TemplateVersionInput
{
    [StringLength(300)] public string? ChangeNotes { get; set; }
    [Required] public List<SectionDef> Sections { get; set; } = [];
}

public class TemplateVersionStatusInput
{
    [Required] public TemplateVersionStatus? Status { get; set; }
}

public record ThemeAdminDto(
    int Id, string Key, string Name, string Description, CatalogStatus Status, bool IsPremium, int SortOrder,
    ThemeTokens Tokens, int InUseBy);

public class ThemeInput
{
    [Required, StringLength(40, MinimumLength = 2)] public string Key { get; set; } = "";
    [Required, StringLength(80, MinimumLength = 2)] public string Name { get; set; } = "";
    [StringLength(400)] public string Description { get; set; } = "";
    public bool IsPremium { get; set; }
    [Range(0, 1000)] public int SortOrder { get; set; }
    public CatalogStatus Status { get; set; } = CatalogStatus.Active;
    [Required] public ThemeTokens Tokens { get; set; } = null!;
}

// ---------- Fase 3a: paket, tagihan, transaksi ----------

public record PlanDto(
    int Id, string Key, string Name, string Description, long PriceIdr, int DurationDays,
    int MaxInvitations, int MaxGuestsPerInvitation, int MaxPhotosPerInvitation, bool AllowPremiumTemplates,
    bool Active, int SortOrder);

public class PlanInput
{
    [Required, StringLength(30, MinimumLength = 2), RegularExpression("^[a-z0-9][a-z0-9-]*$", ErrorMessage = "Kunci: huruf kecil, angka, dan strip.")]
    public string Key { get; set; } = "";
    [Required, StringLength(60, MinimumLength = 2)] public string Name { get; set; } = "";
    [StringLength(300)] public string Description { get; set; } = "";
    [Range(0, 1_000_000_000)] public long PriceIdr { get; set; }
    [Range(0, 3650)] public int DurationDays { get; set; }
    [Range(1, 1000)] public int MaxInvitations { get; set; } = 1;
    [Range(1, 100_000)] public int MaxGuestsPerInvitation { get; set; } = 50;
    [Range(0, 1000)] public int MaxPhotosPerInvitation { get; set; } = 10;
    public bool AllowPremiumTemplates { get; set; }
    public bool Active { get; set; } = true;
    [Range(0, 1000)] public int SortOrder { get; set; }
}

public record BillingDto(
    PlanDto Plan, bool IsFree, DateTime? StartsAt, DateTime? EndsAt, int InvitationsUsed, string Provider, bool MockProvider);

public class CheckoutInput
{
    [Required, StringLength(30)] public string PlanKey { get; set; } = "";
}

public class SimulateInput
{
    [Required, RegularExpression("^(paid|failed|expired)$", ErrorMessage = "Hasil: paid, failed, atau expired.")]
    public string Outcome { get; set; } = "paid";
}

public record OrderDto(
    int Id, string InvoiceNo, string PlanKey, string PlanName, long AmountIdr, OrderStatus Status,
    DateTime CreatedAt, DateTime ExpiresAt, DateTime? PaidAt, string Provider, string? PayUrl);

public record PlatformOrderDto(
    int Id, string InvoiceNo, int TenantId, string TenantName, string PlanKey, string PlanName, long AmountIdr,
    OrderStatus Status, DateTime CreatedAt, DateTime? PaidAt, string Provider);

public record PlanRevenueDto(string Key, string Name, int PaidOrders, long RevenueIdr);
public record MonthRevenueDto(string Month, int PaidOrders, long RevenueIdr);
public record RevenueReportDto(
    long RevenueIdr, int PaidOrders, int PendingOrders, int FailedOrders, int ExpiredOrders, int ActiveSubscriptions,
    IReadOnlyList<PlanRevenueDto> ByPlan, IReadOnlyList<MonthRevenueDto> ByMonth);
