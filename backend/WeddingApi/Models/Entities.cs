namespace WeddingApi.Models;

public enum WishStatus
{
    Pending = 0,
    Approved = 1,
    Hidden = 2
}

public class AdminUser
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Satu baris saja (Id = 1): seluruh teks dan media utama undangan.</summary>
public class WeddingSettings
{
    public int Id { get; set; } = 1;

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

public class WeddingEvent
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public DateOnly EventDate { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public string VenueName { get; set; } = "";
    public string Address { get; set; } = "";
    public string? MapUrl { get; set; }
    public int SortOrder { get; set; }
}

public class StoryItem
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string DateLabel { get; set; } = "";
    public string Body { get; set; } = "";
    public int SortOrder { get; set; }
}

public class Photo
{
    public int Id { get; set; }
    public string Url { get; set; } = "";
    /// <summary>Kunci objek di storage; dipakai saat menghapus file.</summary>
    public string StorageKey { get; set; } = "";
    public string? Caption { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class GiftAccount
{
    public int Id { get; set; }
    public string Bank { get; set; } = "";
    public string AccountNumber { get; set; } = "";
    public string AccountHolder { get; set; } = "";
    public int SortOrder { get; set; }
}

public class Guest
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Token acak untuk tautan personal (?g=slug). Tidak bisa ditebak.</summary>
    public string Slug { get; set; } = "";
    public string? Phone { get; set; }
    public string? Group { get; set; }
    public int MaxGuests { get; set; } = 2;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Rsvp? Rsvp { get; set; }
}

public class Rsvp
{
    public int Id { get; set; }
    public int? GuestId { get; set; }
    public Guest? Guest { get; set; }
    public string Name { get; set; } = "";
    public bool Attending { get; set; }
    public int GuestCount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class Wish
{
    public int Id { get; set; }
    public int? GuestId { get; set; }
    public Guest? Guest { get; set; }
    public string Name { get; set; } = "";
    public string Message { get; set; } = "";
    public WishStatus Status { get; set; } = WishStatus.Approved;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
