using System.ComponentModel.DataAnnotations;
using WeddingApi.Dtos;
using WeddingApi.Models;
using WeddingApi.Services;
using Xunit;

namespace WeddingApi.Tests;

public class SlugGeneratorTests
{
    [Fact]
    public void Create_ReturnsRequestedLengthWithSafeCharacters()
    {
        var slug = SlugGenerator.Create(12);
        Assert.Equal(12, slug.Length);
        Assert.All(slug, c => Assert.True(char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c)));
    }

    [Fact]
    public void Create_IsEffectivelyUnique()
    {
        var set = Enumerable.Range(0, 5000).Select(_ => SlugGenerator.Create()).ToHashSet();
        Assert.Equal(5000, set.Count);
    }
}

public class FileSnifferTests
{
    [Fact]
    public void Detects_Jpeg_Png_Webp()
    {
        Assert.Equal(".jpg", FileSniffer.Detect([0xFF, 0xD8, 0xFF, 0xE0], UploadKind.Image)?.Extension);
        Assert.Equal(".png", FileSniffer.Detect([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], UploadKind.Image)?.Extension);
        var webp = "RIFF\0\0\0\0WEBP"u8.ToArray();
        Assert.Equal(".webp", FileSniffer.Detect(webp, UploadKind.Image)?.Extension);
    }

    [Fact]
    public void Rejects_ExecutablesAndSvgDisguisedAsImages()
    {
        Assert.Null(FileSniffer.Detect("MZ\x90\0\x03\0\0\0"u8.ToArray(), UploadKind.Image));
        Assert.Null(FileSniffer.Detect("<svg xmlns="u8.ToArray(), UploadKind.Image));
    }

    [Fact]
    public void Audio_AcceptsMp3Only()
    {
        Assert.Equal(".mp3", FileSniffer.Detect("ID3\x04\0\0"u8.ToArray(), UploadKind.Audio)?.Extension);
        Assert.Null(FileSniffer.Detect([0xFF, 0xD8, 0xFF, 0xE0], UploadKind.Audio));
    }
}

public class EventMapperTests
{
    [Fact]
    public void StartsAtUtc_SubtractsTimeZoneOffset()
    {
        var e = new WeddingEvent
        {
            Title = "Akad", EventDate = new DateOnly(2027, 3, 20), StartTime = new TimeOnly(8, 0),
            VenueName = "V", Address = "A"
        };
        var dto = EventMapper.ToDto(e, 420); // WIB = UTC+7
        Assert.Equal(new DateTime(2027, 3, 20, 1, 0, 0, DateTimeKind.Utc), dto.StartsAtUtc);
        Assert.Equal("2027-03-20", dto.EventDate);
        Assert.Equal("08:00", dto.StartTime);
        Assert.Null(dto.EndsAtUtc);
    }
}

public class HttpUrlAttributeTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("https://maps.google.com/?q=a", true)]
    [InlineData("http://example.com", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:text/html;base64,AAAA", false)]
    [InlineData("//evil.example", false)]
    public void ValidatesSchemes(string? value, bool expected)
    {
        var attr = new HttpUrlAttribute();
        Assert.Equal(expected, attr.IsValid(value));
    }

    [Fact]
    public void RelativePath_OnlyWhenAllowed()
    {
        Assert.True(new HttpUrlAttribute(true).IsValid("/uploads/media/a.jpg"));
        Assert.False(new HttpUrlAttribute(false).IsValid("/uploads/media/a.jpg"));
    }
}

public class ConnectionStringHelperTests
{
    [Fact]
    public void ConvertsPostgresUrl()
    {
        var cs = ConnectionStringHelper.Normalize("postgres://user:p%40ss@db.example.com:5432/wedding?sslmode=require");
        Assert.Contains("Host=db.example.com", cs);
        Assert.Contains("Database=wedding", cs);
        Assert.Contains("Username=user", cs);
        Assert.Contains("Password=p@ss", cs);
    }

    [Fact]
    public void PassesThroughNpgsqlFormat()
    {
        const string raw = "Host=localhost;Database=x";
        Assert.Equal(raw, ConnectionStringHelper.Normalize(raw));
    }
}

public class InvitationSlugTests
{
    [Theory]
    [InlineData("laras-bima", true)]
    [InlineData("abc", true)]
    [InlineData("ab", false)]                // terlalu pendek
    [InlineData("Laras-Bima", false)]        // huruf besar (harus dinormalkan dulu)
    [InlineData("-laras", false)]
    [InlineData("laras--bima", false)]
    [InlineData("laras_bima", false)]
    [InlineData("admin", false)]             // dicadangkan sistem
    [InlineData("api", false)]
    [InlineData("platform", false)]
    public void Validate(string slug, bool valid) =>
        Assert.Equal(valid, InvitationSlug.Validate(slug) is null);

    [Fact]
    public void Validate_RejectsTooLong() =>
        Assert.NotNull(InvitationSlug.Validate(new string('a', 51)));

    [Fact]
    public void Normalize_LowercasesAndTrims() =>
        Assert.Equal("laras-bima", InvitationSlug.Normalize("  Laras-Bima "));

    [Theory]
    [InlineData("Laras & Bima 2027", "laras-bima-2027")]
    [InlineData("  Pernikahan   Ayu  ", "pernikahan-ayu")]
    [InlineData("Café Résumé", "cafe-resume")]
    public void FromTitle_MakesValidSlug(string title, string expected)
    {
        var slug = InvitationSlug.FromTitle(title);
        Assert.Equal(expected, slug);
        Assert.Null(InvitationSlug.Validate(slug));
    }

    [Fact]
    public void FromTitle_FallsBackWhenNothingUsable()
    {
        var slug = InvitationSlug.FromTitle("!!!");
        Assert.Null(InvitationSlug.Validate(slug));
    }

    [Fact]
    public void WithSuffix_StaysValidAndWithinLimit()
    {
        var slug = InvitationSlug.WithSuffix(new string('a', 50));
        Assert.Null(InvitationSlug.Validate(slug));
    }
}
