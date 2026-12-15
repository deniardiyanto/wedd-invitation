using Microsoft.EntityFrameworkCore;
using WeddingApi.Models;
using WeddingApi.Services;

namespace WeddingApi.Data;

public static class SeedData
{
    public static async Task RunAsync(AppDbContext db, IConfiguration config, ILogger logger)
    {
        await SeedAdminAsync(db, config, logger);
        if (config.GetValue("Seed:SampleData", false)) await SeedSampleAsync(db, logger);
    }

    private static async Task SeedAdminAsync(AppDbContext db, IConfiguration config, ILogger logger)
    {
        if (await db.AdminUsers.AnyAsync()) return;

        var email = config["Seed:AdminEmail"]?.Trim().ToLowerInvariant();
        var password = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            logger.LogWarning("Belum ada admin. Isi Seed:AdminEmail dan Seed:AdminPassword lalu jalankan ulang.");
            return;
        }
        if (password.Length < 10)
            throw new InvalidOperationException("Seed:AdminPassword minimal 10 karakter.");

        db.AdminUsers.Add(new AdminUser { Email = email, PasswordHash = BCrypt.Net.BCrypt.HashPassword(password, 11) });
        await db.SaveChangesAsync();
        logger.LogInformation("Admin awal dibuat: {Email}. Segera ganti kata sandi dan kosongkan Seed:AdminPassword.", email);
    }

    /// <summary>Data contoh fiktif. Ganti semuanya lewat CMS setelah aplikasi berjalan.</summary>
    private static async Task SeedSampleAsync(AppDbContext db, ILogger logger)
    {
        if (await db.Settings.AnyAsync()) return;

        db.Settings.Add(new WeddingSettings
        {
            BrideName = "Laras", BrideFullName = "Laras Ayu Pramesti",
            BrideParents = "Putri dari Bapak Hendra Wijaya & Ibu Sri Rahayu", BrideInstagram = "laras.contoh",
            GroomName = "Bima", GroomFullName = "Bima Satria Nugraha, S.T.",
            GroomParents = "Putra dari Bapak Agus Santoso & Ibu Dewi Lestari", GroomInstagram = "bima.contoh",
            OpeningText = "Dengan penuh syukur, kami mengabarkan bahwa dua hati yang saling menemukan akan segera menjadi satu keluarga.",
            QuoteText = "Dari sekian banyak kemungkinan di dunia ini, kami bersyukur dipertemukan, saling memilih, dan memutuskan untuk berjalan bersama.",
            QuoteSource = "Untuk kita, hari ini dan seterusnya",
            InviteText = "Merupakan kebahagiaan bagi kami apabila Bapak/Ibu/Saudara/i berkenan hadir dan memberikan doa restu pada acara pernikahan kami.",
            GiftText = "Kehadiran dan doa Anda sudah menjadi hadiah terindah. Bila ingin berbagi tanda kasih, Anda dapat menggunakan rekening berikut.",
            PrayerText = "Semoga cinta yang kami bangun menjadi rumah yang tenang, penuh tawa, dan saling menguatkan. Terima kasih atas doa terbaik Anda.",
            PrayerSource = "Doa kami untuk kita semua",
            ClosingText = "Atas kehadiran, doa, dan restu Bapak/Ibu/Saudara/i, kami mengucapkan terima kasih yang sebesar-besarnya.",
            TimeZoneLabel = "WIB", UtcOffsetMinutes = 420
        });

        db.Events.AddRange(
            new WeddingEvent
            {
                Title = "Akad Nikah", EventDate = new DateOnly(2027, 3, 20), StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(10, 0),
                VenueName = "Pendopo Taman Asri", Address = "Jl. Contoh No. 12, Yogyakarta",
                MapUrl = "https://www.google.com/maps/search/?api=1&query=Yogyakarta", SortOrder = 1
            },
            new WeddingEvent
            {
                Title = "Resepsi", EventDate = new DateOnly(2027, 3, 20), StartTime = new TimeOnly(11, 0), EndTime = new TimeOnly(14, 0),
                VenueName = "Pendopo Taman Asri", Address = "Jl. Contoh No. 12, Yogyakarta",
                MapUrl = "https://www.google.com/maps/search/?api=1&query=Yogyakarta", SortOrder = 2
            });

        db.Story.AddRange(
            new StoryItem { Title = "Pertemuan Pertama", DateLabel = "2019", Body = "Kami bertemu di sebuah acara kampus. Obrolan singkat tentang kopi dan buku berubah menjadi percakapan yang tidak ingin kami akhiri.", SortOrder = 1 },
            new StoryItem { Title = "Bertumbuh Bersama", DateLabel = "2022", Body = "Jarak dan kesibukan menguji kami. Dari situ kami belajar bahwa pulang bukan soal tempat, melainkan siapa yang menunggu.", SortOrder = 2 },
            new StoryItem { Title = "Lamaran", DateLabel = "2026", Body = "Dengan restu keluarga, kami memutuskan untuk melangkah lebih jauh dan mengikat janji dalam pernikahan.", SortOrder = 3 });

        db.Gifts.AddRange(
            new GiftAccount { Bank = "Bank Contoh A", AccountNumber = "1234567890", AccountHolder = "Laras Ayu Pramesti", SortOrder = 1 },
            new GiftAccount { Bank = "Bank Contoh B", AccountNumber = "0987654321", AccountHolder = "Bima Satria Nugraha", SortOrder = 2 });

        var demoGuest = new Guest { Name = "Deni Uty", Slug = SlugGenerator.Create(), MaxGuests = 3, Group = "Teman" };
        db.Guests.Add(demoGuest);

        db.Wishes.AddRange(
            new Wish { Name = "Sahabat Lama", Message = "Selamat menempuh hidup baru! Semoga selalu bahagia dan saling menguatkan.", Status = WishStatus.Approved },
            new Wish { Name = "Keluarga Besar", Message = "Barakallah untuk kalian berdua. Ditunggu kabar bahagianya setiap hari.", Status = WishStatus.Approved });

        await db.SaveChangesAsync();
        logger.LogInformation("Data contoh dibuat. Tautan tamu contoh: /?g={Slug}", demoGuest.Slug);
    }
}
