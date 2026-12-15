using WeddingApi.Models;

namespace WeddingApi.Services;

/// <summary>Isi awal undangan baru: teks netral yang mudah diganti. Nama mempelai sengaja dikosongkan.</summary>
public static class SettingsDefaults
{
    public static WeddingSettings Create(int invitationId, int tenantId) => new()
    {
        InvitationId = invitationId,
        TenantId = tenantId,
        OpeningText = "Dengan penuh syukur, kami mengabarkan bahwa dua hati yang saling menemukan akan segera menjadi satu keluarga.",
        QuoteText = "Dari sekian banyak kemungkinan di dunia ini, kami bersyukur dipertemukan dan memutuskan untuk berjalan bersama.",
        InviteText = "Merupakan kebahagiaan bagi kami apabila Bapak/Ibu/Saudara/i berkenan hadir dan memberikan doa restu.",
        GiftText = "Kehadiran dan doa Anda sudah menjadi hadiah terindah. Bila ingin berbagi tanda kasih, Anda dapat menggunakan rekening berikut.",
        PrayerText = "Semoga cinta yang kami bangun menjadi rumah yang tenang, penuh tawa, dan saling menguatkan.",
        ClosingText = "Atas kehadiran, doa, dan restu Bapak/Ibu/Saudara/i, kami mengucapkan terima kasih yang sebesar-besarnya.",
        TimeZoneLabel = "WIB",
        UtcOffsetMinutes = 420
    };
}
