using Microsoft.EntityFrameworkCore;
using WeddingApi.Models;

namespace WeddingApi.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AdminUser> AdminUsers => Set<AdminUser>();
    public DbSet<WeddingSettings> Settings => Set<WeddingSettings>();
    public DbSet<WeddingEvent> Events => Set<WeddingEvent>();
    public DbSet<StoryItem> Story => Set<StoryItem>();
    public DbSet<Photo> Photos => Set<Photo>();
    public DbSet<GiftAccount> Gifts => Set<GiftAccount>();
    public DbSet<Guest> Guests => Set<Guest>();
    public DbSet<Rsvp> Rsvps => Set<Rsvp>();
    public DbSet<Wish> Wishes => Set<Wish>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<AdminUser>(e =>
        {
            e.ToTable("admin_users");
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.PasswordHash).HasMaxLength(100);
            e.HasIndex(x => x.Email).IsUnique();
        });

        b.Entity<WeddingSettings>(e =>
        {
            e.ToTable("wedding_settings");
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.TimeZoneLabel).HasMaxLength(10);
        });

        b.Entity<WeddingEvent>(e =>
        {
            e.ToTable("events");
            e.Property(x => x.Title).HasMaxLength(100);
            e.Property(x => x.VenueName).HasMaxLength(150);
            e.Property(x => x.Address).HasMaxLength(400);
            e.Property(x => x.MapUrl).HasMaxLength(500);
            e.HasIndex(x => new { x.SortOrder, x.EventDate });
        });

        b.Entity<StoryItem>(e =>
        {
            e.ToTable("story_items");
            e.Property(x => x.Title).HasMaxLength(100);
            e.Property(x => x.DateLabel).HasMaxLength(60);
            e.Property(x => x.Body).HasMaxLength(1200);
        });

        b.Entity<Photo>(e =>
        {
            e.ToTable("photos");
            e.Property(x => x.Url).HasMaxLength(600);
            e.Property(x => x.StorageKey).HasMaxLength(300);
            e.Property(x => x.Caption).HasMaxLength(200);
            e.HasIndex(x => x.SortOrder);
        });

        b.Entity<GiftAccount>(e =>
        {
            e.ToTable("gift_accounts");
            e.Property(x => x.Bank).HasMaxLength(60);
            e.Property(x => x.AccountNumber).HasMaxLength(40);
            e.Property(x => x.AccountHolder).HasMaxLength(100);
        });

        b.Entity<Guest>(e =>
        {
            e.ToTable("guests");
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Slug).HasMaxLength(32);
            e.Property(x => x.Phone).HasMaxLength(30);
            e.Property(x => x.Group).HasMaxLength(60);
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => x.Name);
            e.HasOne(x => x.Rsvp).WithOne(r => r.Guest).HasForeignKey<Rsvp>(r => r.GuestId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Rsvp>(e =>
        {
            e.ToTable("rsvps");
            e.Property(x => x.Name).HasMaxLength(100);
            e.HasIndex(x => x.GuestId).IsUnique(); // NULL boleh berulang di PostgreSQL
        });

        b.Entity<Wish>(e =>
        {
            e.ToTable("wishes");
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Message).HasMaxLength(500);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(10);
            e.HasIndex(x => new { x.Status, x.CreatedAt });
            e.HasOne(x => x.Guest).WithMany().HasForeignKey(x => x.GuestId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
