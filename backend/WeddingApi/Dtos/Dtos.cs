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
    string PublicPath, DateTime CreatedAt, DateTime UpdatedAt, DateTime? PublishedAt);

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
    GuestPublicDto? Guest);
