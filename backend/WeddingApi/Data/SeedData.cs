using Microsoft.EntityFrameworkCore;
using WeddingApi.Models;
using WeddingApi.Services;

namespace WeddingApi.Data;

/// <summary>Dijalankan saat startup dengan TenantScope.Bypass = true (lihat Program.cs).</summary>
public static class SeedData
{
    public static async Task RunAsync(AppDbContext db, IConfiguration config, ILogger logger)
    {
        await CatalogSeed.RunAsync(db, logger);
        await SeedPlansAsync(db, logger);
        await SeedSuperAdminAsync(db, config, logger);
        if (config.GetValue("Seed:SampleData", false)) await SeedDemoAsync(db, config, logger);
    }

    /// <summary>
    /// Paket contoh (harga dan batas hanya contoh; Super Admin dapat mengubahnya di panel). Idempotent: hanya menambah kunci yang belum ada.
    /// Paket "free" selalu ada karena menjadi paket bawaan semua tenant.
    /// </summary>
    private static async Task SeedPlansAsync(AppDbContext db, ILogger logger)
    {
        var have = (await db.Plans.Select(p => p.Key).ToListAsync()).ToHashSet();
        (string Key, string Name, string Desc, long Price, int Days, int Inv, int Guests, int Photos, bool Premium)[] defaults =
        [
            ("free", "Gratis", "Untuk mencoba: tema dasar dan batas kecil.", 0, 0, 3, 100, 15, false),
            ("basic", "Basic", "Lebih banyak tamu dan foto, tema dasar.", 99_000, 365, 5, 400, 40, false),
            ("premium", "Premium", "Semua template premium dan batas besar.", 249_000, 365, 15, 1500, 120, true),
        ];
        var order = await db.Plans.CountAsync();
        foreach (var d in defaults.Where(x => !have.Contains(x.Key)))
        {
            db.Plans.Add(new Plan
            {
                Key = d.Key, Name = d.Name, Description = d.Desc, PriceIdr = d.Price, DurationDays = d.Days,
                MaxInvitations = d.Inv, MaxGuestsPerInvitation = d.Guests, MaxPhotosPerInvitation = d.Photos,
                AllowPremiumTemplates = d.Premium, SortOrder = order++
            });
        }
        if (db.ChangeTracker.HasChanges()) { await db.SaveChangesAsync(); logger.LogInformation("Paket bawaan diperiksa: yang belum ada ditambahkan."); }
    }

    private static async Task SeedSuperAdminAsync(AppDbContext db, IConfiguration config, ILogger logger)
    {
        if (await db.Users.AnyAsync(u => u.IsSuperAdmin)) return;

        var email = config["Seed:AdminEmail"]?.Trim().ToLowerInvariant();
        var password = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            logger.LogWarning("Belum ada Super Admin. Isi Seed:AdminEmail dan Seed:AdminPassword lalu jalankan ulang.");
            return;
        }
        if (password.Length < 10)
            throw new InvalidOperationException("Seed:AdminPassword minimal 10 karakter.");

        db.Users.Add(new AppUser { Email = email, IsSuperAdmin = true, PasswordHash = BCrypt.Net.BCrypt.HashPassword(password, 11) });
        await db.SaveChangesAsync();
        logger.LogInformation("Super Admin awal dibuat: {Email}. Segera ganti kata sandi dan kosongkan Seed:AdminPassword.", email);
    }

    /// <summary>Tenant demo (data fiktif) dengan satu undangan terbit. Hanya bila database belum punya tenant.</summary>
    private static async Task SeedDemoAsync(AppDbContext db, IConfiguration config, ILogger logger)
    {
        if (await db.Tenants.AnyAsync()) return;

        var email = config["Seed:DemoEmail"]?.Trim().ToLowerInvariant();
        var password = config["Seed:DemoPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            logger.LogInformation("Data demo dilewati: isi Seed:DemoEmail dan Seed:DemoPassword untuk membuat tenant demo.");
            return;
        }
        if (password.Length < 10)
            throw new InvalidOperationException("Seed:DemoPassword minimal 10 karakter.");

        var tenant = new Tenant { Name = "Studio Demo" };
        var user = new AppUser { Email = email, PasswordHash = BCrypt.Net.BCrypt.HashPassword(password, 11) };
        db.Memberships.Add(new Membership { Tenant = tenant, User = user, Role = MembershipRoles.Owner });
        await db.SaveChangesAsync();

        var inv = new Invitation
        {
            TenantId = tenant.Id, Slug = "laras-bima", Title = "Pernikahan Laras & Bima",
            Status = InvitationStatus.Published, PublishedAt = DateTime.UtcNow
        };
        db.Invitations.Add(inv);
        await db.SaveChangesAsync();

        int t = tenant.Id, i = inv.Id;

        var s = SettingsDefaults.Create(i, t);
        s.BrideName = "Laras"; s.BrideFullName = "Laras Ayu Pramesti";
        s.BrideParents = "Putri dari Bapak Hendra Wijaya & Ibu Sri Rahayu"; s.BrideInstagram = "laras.contoh";
        s.GroomName = "Bima"; s.GroomFullName = "Bima Satria Nugraha, S.T.";
        s.GroomParents = "Putra dari Bapak Agus Santoso & Ibu Dewi Lestari"; s.GroomInstagram = "bima.contoh";
        s.QuoteSource = "Untuk kita, hari ini dan seterusnya";
        s.PrayerSource = "Doa kami untuk kita semua";
        db.Settings.Add(s);

        db.Events.AddRange(
            new WeddingEvent
            {
                TenantId = t, InvitationId = i, Title = "Akad Nikah", EventDate = new DateOnly(2027, 3, 20),
                StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(10, 0),
                VenueName = "Pendopo Taman Asri", Address = "Jl. Contoh No. 12, Yogyakarta",
                MapUrl = "https://www.google.com/maps/search/?api=1&query=Yogyakarta", SortOrder = 1
            },
            new WeddingEvent
            {
                TenantId = t, InvitationId = i, Title = "Resepsi", EventDate = new DateOnly(2027, 3, 20),
                StartTime = new TimeOnly(11, 0), EndTime = new TimeOnly(14, 0),
                VenueName = "Pendopo Taman Asri", Address = "Jl. Contoh No. 12, Yogyakarta",
                MapUrl = "https://www.google.com/maps/search/?api=1&query=Yogyakarta", SortOrder = 2
            });

        db.Story.AddRange(
            new StoryItem { TenantId = t, InvitationId = i, Title = "Pertemuan Pertama", DateLabel = "2019", Body = "Kami bertemu di sebuah acara kampus. Obrolan singkat tentang kopi dan buku berubah menjadi percakapan yang tidak ingin kami akhiri.", SortOrder = 1 },
            new StoryItem { TenantId = t, InvitationId = i, Title = "Bertumbuh Bersama", DateLabel = "2022", Body = "Jarak dan kesibukan menguji kami. Dari situ kami belajar bahwa pulang bukan soal tempat, melainkan siapa yang menunggu.", SortOrder = 2 },
            new StoryItem { TenantId = t, InvitationId = i, Title = "Lamaran", DateLabel = "2026", Body = "Dengan restu keluarga, kami memutuskan untuk melangkah lebih jauh dan mengikat janji dalam pernikahan.", SortOrder = 3 });

        db.Gifts.AddRange(
            new GiftAccount { TenantId = t, InvitationId = i, Bank = "Bank Contoh A", AccountNumber = "1234567890", AccountHolder = "Laras Ayu Pramesti", SortOrder = 1 },
            new GiftAccount { TenantId = t, InvitationId = i, Bank = "Bank Contoh B", AccountNumber = "0987654321", AccountHolder = "Bima Satria Nugraha", SortOrder = 2 });

        var demoGuest = new Guest { TenantId = t, InvitationId = i, Name = "Deni Uty", Slug = SlugGenerator.Create(), MaxGuests = 3, Group = "Teman" };
        db.Guests.Add(demoGuest);

        db.Wishes.AddRange(
            new Wish { TenantId = t, InvitationId = i, Name = "Sahabat Lama", Message = "Selamat menempuh hidup baru! Semoga selalu bahagia dan saling menguatkan.", Status = WishStatus.Approved },
            new Wish { TenantId = t, InvitationId = i, Name = "Keluarga Besar", Message = "Barakallah untuk kalian berdua. Ditunggu kabar bahagianya setiap hari.", Status = WishStatus.Approved });

        await db.SaveChangesAsync();

        // Demo diterbitkan lewat jalur yang sama dengan produksi: halaman publik membaca snapshot.
        var design = new DesignService(db);
        await design.EnsureDesignAsync(i, t, CancellationToken.None);
        await design.PublishAsync(inv, null, CancellationToken.None);
        await db.SaveChangesAsync();
        logger.LogInformation("Tenant demo dibuat (login: {Email}). Undangan: /i/laras-bima, tautan tamu contoh: /i/laras-bima?g={Slug}", email, demoGuest.Slug);
    }
}
