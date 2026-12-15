using System.Security.Cryptography;
using Npgsql;
using WeddingApi.Dtos;
using WeddingApi.Models;

namespace WeddingApi.Services;

public static class SlugGenerator
{
    private const string Alphabet = "abcdefghijklmnopqrstuvwxyz0123456789";

    /// <summary>Token acak kriptografis (default 12 karakter, ~62 bit) untuk tautan tamu.</summary>
    public static string Create(int length = 12)
    {
        var chars = new char[length];
        for (var i = 0; i < length; i++)
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new string(chars);
    }
}

public enum UploadKind { Image, Audio }

public static class FileSniffer
{
    /// <summary>
    /// Mengenali tipe file dari magic bytes (bukan dari nama/Content-Type yang bisa dipalsukan).
    /// Mengembalikan null bila tidak dikenali atau tidak sesuai jenis yang diminta.
    /// </summary>
    public static (string Extension, string ContentType)? Detect(ReadOnlySpan<byte> h, UploadKind kind)
    {
        if (kind == UploadKind.Image)
        {
            if (h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return (".jpg", "image/jpeg");
            if (h.Length >= 8 && h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47 &&
                h[4] == 0x0D && h[5] == 0x0A && h[6] == 0x1A && h[7] == 0x0A) return (".png", "image/png");
            if (h.Length >= 12 && h[0] == 'R' && h[1] == 'I' && h[2] == 'F' && h[3] == 'F' &&
                h[8] == 'W' && h[9] == 'E' && h[10] == 'B' && h[11] == 'P') return (".webp", "image/webp");
            return null;
        }

        // Audio: MP3 (ID3 tag atau frame sync)
        if (h.Length >= 3 && h[0] == 'I' && h[1] == 'D' && h[2] == '3') return (".mp3", "audio/mpeg");
        if (h.Length >= 2 && h[0] == 0xFF && (h[1] & 0xE0) == 0xE0) return (".mp3", "audio/mpeg");
        return null;
    }
}

public static class ConnectionStringHelper
{
    /// <summary>Menerima format Npgsql biasa maupun URL postgres://user:pass@host:5432/db (Neon, Render, Railway, dll).</summary>
    public static string Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            throw new InvalidOperationException("ConnectionStrings:Default (atau DATABASE_URL) belum diisi.");

        if (!raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            return raw;

        var uri = new Uri(raw);
        var userInfo = uri.UserInfo.Split(':', 2);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        var ssl = (query["sslmode"] ?? "require").Replace("-", "");

        var b = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
            SslMode = Enum.Parse<SslMode>(ssl, ignoreCase: true)
        };
        return b.ConnectionString;
    }
}

public static class EventMapper
{
    public static EventDto ToDto(WeddingEvent e, int utcOffsetMinutes)
    {
        var offset = TimeSpan.FromMinutes(utcOffsetMinutes);
        DateTime ToUtc(TimeOnly t) =>
            new DateTimeOffset(DateTime.SpecifyKind(e.EventDate.ToDateTime(t), DateTimeKind.Unspecified), offset).UtcDateTime;

        return new EventDto(
            e.Id, e.Title, e.EventDate.ToString("yyyy-MM-dd"), e.StartTime.ToString("HH:mm"),
            e.EndTime?.ToString("HH:mm"), e.VenueName, e.Address, e.MapUrl,
            ToUtc(e.StartTime), e.EndTime is { } end ? ToUtc(end) : null, e.SortOrder);
    }

    public static void Apply(EventInput input, WeddingEvent e)
    {
        e.Title = input.Title.Trim();
        e.EventDate = DateOnly.ParseExact(input.EventDate, "yyyy-MM-dd");
        e.StartTime = TimeOnly.ParseExact(input.StartTime, "HH:mm");
        e.EndTime = string.IsNullOrWhiteSpace(input.EndTime) ? null : TimeOnly.ParseExact(input.EndTime, "HH:mm");
        e.VenueName = input.VenueName.Trim();
        e.Address = input.Address.Trim();
        e.MapUrl = string.IsNullOrWhiteSpace(input.MapUrl) ? null : input.MapUrl.Trim();
        e.SortOrder = input.SortOrder;
    }
}
