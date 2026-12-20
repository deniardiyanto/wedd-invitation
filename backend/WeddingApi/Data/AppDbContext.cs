using Microsoft.EntityFrameworkCore;
using WeddingApi.Models;

namespace WeddingApi.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options, TenantScope scope) : DbContext(options)
{
    // Dibaca oleh query filter (dievaluasi per query, bukan saat model dibuat).
    public TenantScope Scope { get; } = scope;

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Membership> Memberships => Set<Membership>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<WeddingSettings> Settings => Set<WeddingSettings>();
    public DbSet<WeddingEvent> Events => Set<WeddingEvent>();
    public DbSet<StoryItem> Story => Set<StoryItem>();
    public DbSet<Photo> Photos => Set<Photo>();
    public DbSet<GiftAccount> Gifts => Set<GiftAccount>();
    public DbSet<Guest> Guests => Set<Guest>();
    public DbSet<Rsvp> Rsvps => Set<Rsvp>();
    public DbSet<Wish> Wishes => Set<Wish>();

    public DbSet<Template> Templates => Set<Template>();
    public DbSet<TemplateVersion> TemplateVersions => Set<TemplateVersion>();
    public DbSet<Theme> Themes => Set<Theme>();
    public DbSet<InvitationDesign> Designs => Set<InvitationDesign>();
    public DbSet<InvitationPublication> Publications => Set<InvitationPublication>();

    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<PaymentOrder> Orders => Set<PaymentOrder>();
    public DbSet<PaymentEvent> PaymentEvents => Set<PaymentEvent>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // ---------- Platform ----------
        b.Entity<Tenant>(e =>
        {
            e.ToTable("tenants");
            e.Property(x => x.Name).HasMaxLength(120);
        });

        b.Entity<AppUser>(e =>
        {
            e.ToTable("users");
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.PasswordHash).HasMaxLength(100);
            e.HasIndex(x => x.Email).IsUnique();
        });

        b.Entity<Membership>(e =>
        {
            e.ToTable("memberships");
            e.Property(x => x.Role).HasMaxLength(20);
            e.HasIndex(x => new { x.UserId, x.TenantId }).IsUnique();
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_logs");
            e.Property(x => x.Action).HasMaxLength(60);
            e.Property(x => x.EntityType).HasMaxLength(40);
            e.Property(x => x.EntityId).HasMaxLength(40);
            e.Property(x => x.Detail).HasMaxLength(500);
            e.Property(x => x.Ip).HasMaxLength(64);
            e.HasIndex(x => x.CreatedAt);
            e.HasIndex(x => new { x.TenantId, x.CreatedAt });
        });

        // ---------- Undangan ----------
        b.Entity<Invitation>(e =>
        {
            e.ToTable("invitations");
            e.Property(x => x.Slug).HasMaxLength(50);
            e.Property(x => x.Title).HasMaxLength(120);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(10);
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.Status });
            // Kunci alternatif (Id, TenantId): target FK komposit dari semua tabel anak,
            // sehingga di level database sebuah baris anak TIDAK BISA menunjuk undangan milik tenant lain.
            e.HasAlternateKey(x => new { x.Id, x.TenantId });
            e.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });
        TenantFilter<Invitation>(b);

        b.Entity<WeddingSettings>(e =>
        {
            e.ToTable("wedding_settings");
            e.Property(x => x.TimeZoneLabel).HasMaxLength(10);
            e.HasIndex(x => x.InvitationId).IsUnique();
        });
        InvitationChild<WeddingSettings>(b);

        b.Entity<WeddingEvent>(e =>
        {
            e.ToTable("events");
            e.Property(x => x.Title).HasMaxLength(100);
            e.Property(x => x.VenueName).HasMaxLength(150);
            e.Property(x => x.Address).HasMaxLength(400);
            e.Property(x => x.MapUrl).HasMaxLength(500);
            e.HasIndex(x => new { x.InvitationId, x.SortOrder });
        });
        InvitationChild<WeddingEvent>(b);

        b.Entity<StoryItem>(e =>
        {
            e.ToTable("story_items");
            e.Property(x => x.Title).HasMaxLength(100);
            e.Property(x => x.DateLabel).HasMaxLength(60);
            e.Property(x => x.Body).HasMaxLength(1200);
            e.HasIndex(x => new { x.InvitationId, x.SortOrder });
        });
        InvitationChild<StoryItem>(b);

        b.Entity<Photo>(e =>
        {
            e.ToTable("photos");
            e.Property(x => x.Url).HasMaxLength(600);
            e.Property(x => x.StorageKey).HasMaxLength(300);
            e.Property(x => x.Caption).HasMaxLength(200);
            e.HasIndex(x => new { x.InvitationId, x.SortOrder });
        });
        InvitationChild<Photo>(b);

        b.Entity<GiftAccount>(e =>
        {
            e.ToTable("gift_accounts");
            e.Property(x => x.Bank).HasMaxLength(60);
            e.Property(x => x.AccountNumber).HasMaxLength(40);
            e.Property(x => x.AccountHolder).HasMaxLength(100);
            e.HasIndex(x => new { x.InvitationId, x.SortOrder });
        });
        InvitationChild<GiftAccount>(b);

        b.Entity<Guest>(e =>
        {
            e.ToTable("guests");
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Slug).HasMaxLength(32);
            e.Property(x => x.Phone).HasMaxLength(30);
            e.Property(x => x.Group).HasMaxLength(60);
            e.HasIndex(x => new { x.InvitationId, x.Slug }).IsUnique();
            e.HasIndex(x => new { x.InvitationId, x.Name });
            e.HasOne(x => x.Rsvp).WithOne(r => r.Guest).HasForeignKey<Rsvp>(r => r.GuestId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        InvitationChild<Guest>(b);

        b.Entity<Rsvp>(e =>
        {
            e.ToTable("rsvps");
            e.Property(x => x.Name).HasMaxLength(100);
            e.HasIndex(x => x.GuestId).IsUnique(); // NULL boleh berulang
            e.HasIndex(x => new { x.InvitationId, x.UpdatedAt });
        });
        InvitationChild<Rsvp>(b);

        b.Entity<Wish>(e =>
        {
            e.ToTable("wishes");
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Message).HasMaxLength(500);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(10);
            e.HasIndex(x => new { x.InvitationId, x.Status, x.CreatedAt });
            e.HasOne(x => x.Guest).WithMany().HasForeignKey(x => x.GuestId).OnDelete(DeleteBehavior.SetNull);
        });
        InvitationChild<Wish>(b);

        // ---------- Katalog (global) ----------
        b.Entity<Template>(e =>
        {
            e.ToTable("templates");
            e.Property(x => x.Key).HasMaxLength(40);
            e.Property(x => x.Name).HasMaxLength(80);
            e.Property(x => x.Description).HasMaxLength(400);
            e.Property(x => x.DefaultThemeKey).HasMaxLength(40);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(10);
            e.HasIndex(x => x.Key).IsUnique();
            e.HasMany(x => x.Versions).WithOne(v => v.Template).HasForeignKey(v => v.TemplateId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<TemplateVersion>(e =>
        {
            e.ToTable("template_versions");
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.ChangeNotes).HasMaxLength(300);
            e.HasIndex(x => new { x.TemplateId, x.Number }).IsUnique();
        });
        b.Entity<Theme>(e =>
        {
            e.ToTable("themes");
            e.Property(x => x.Key).HasMaxLength(40);
            e.Property(x => x.Name).HasMaxLength(80);
            e.Property(x => x.Description).HasMaxLength(400);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(10);
            e.HasIndex(x => x.Key).IsUnique();
        });

        // ---------- Desain & terbit per undangan ----------
        b.Entity<InvitationDesign>(e =>
        {
            e.ToTable("invitation_designs");
            e.HasIndex(x => x.InvitationId).IsUnique();
            e.HasOne(x => x.TemplateVersion).WithMany().HasForeignKey(x => x.TemplateVersionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Theme).WithMany().HasForeignKey(x => x.ThemeId).OnDelete(DeleteBehavior.Restrict);
        });
        InvitationChild<InvitationDesign>(b);

        b.Entity<InvitationPublication>(e =>
        {
            e.ToTable("invitation_publications");
            e.Property(x => x.ContentHash).HasMaxLength(64);
            e.Property(x => x.TemplateKey).HasMaxLength(40);
            e.Property(x => x.ThemeKey).HasMaxLength(40);
            e.HasIndex(x => new { x.InvitationId, x.Number }).IsUnique();
        });
        InvitationChild<InvitationPublication>(b);

        // ---------- Paket, langganan, transaksi (Fase 3a) ----------
        b.Entity<Plan>(e =>
        {
            e.ToTable("plans");
            e.Property(x => x.Key).HasMaxLength(30);
            e.Property(x => x.Name).HasMaxLength(60);
            e.Property(x => x.Description).HasMaxLength(300);
            e.HasIndex(x => x.Key).IsUnique();
        });

        b.Entity<Subscription>(e =>
        {
            e.ToTable("subscriptions");
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(10);
            e.HasIndex(x => new { x.TenantId, x.Status });
            e.HasOne(x => x.Plan).WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });
        TenantFilter<Subscription>(b);

        b.Entity<PaymentOrder>(e =>
        {
            e.ToTable("payment_orders");
            e.Property(x => x.InvoiceNo).HasMaxLength(40);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Provider).HasMaxLength(30);
            e.Property(x => x.ProviderRef).HasMaxLength(120);
            e.Property(x => x.PayUrl).HasMaxLength(600);
            e.HasIndex(x => x.InvoiceNo).IsUnique();
            e.HasIndex(x => new { x.Provider, x.ProviderRef }).IsUnique();
            e.HasIndex(x => new { x.TenantId, x.CreatedAt });
            e.HasOne(x => x.Plan).WithMany().HasForeignKey(x => x.PlanId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        });
        TenantFilter<PaymentOrder>(b);

        b.Entity<PaymentEvent>(e =>
        {
            e.ToTable("payment_events");
            e.Property(x => x.Provider).HasMaxLength(30);
            e.Property(x => x.EventId).HasMaxLength(120);
            e.Property(x => x.Result).HasMaxLength(30);
            e.HasIndex(x => new { x.Provider, x.EventId }).IsUnique();
        });
    }

    /// <summary>Hanya baris milik tenant aktif yang terlihat; Bypass membuka semuanya (publik/platform/seed).</summary>
    private void TenantFilter<T>(ModelBuilder b) where T : class, ITenantOwned =>
        b.Entity<T>().HasQueryFilter(e => Scope.Bypass || e.TenantId == Scope.TenantId);

    /// <summary>Anak dari undangan: filter tenant + FK komposit (InvitationId, TenantId) ke undangan.</summary>
    private void InvitationChild<T>(ModelBuilder b) where T : class, IInvitationOwned
    {
        TenantFilter<T>(b);
        b.Entity<T>()
            .HasOne<Invitation>().WithMany()
            .HasForeignKey("InvitationId", "TenantId")
            .HasPrincipalKey("Id", "TenantId")
            .OnDelete(DeleteBehavior.Cascade);
    }

    // ---------- Pertahanan berlapis di sisi tulis ----------

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceTenantBoundaries();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnforceTenantBoundaries();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// Menolak penulisan lintas tenant walau ada bug di controller:
    /// baris baru otomatis memakai tenant aktif, TenantId tidak boleh diubah, dan baris tenant lain tidak boleh disimpan.
    /// </summary>
    private void EnforceTenantBoundaries()
    {
        foreach (var entry in ChangeTracker.Entries<ITenantOwned>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;

            if (entry.State == EntityState.Added && entry.Entity.TenantId == 0 && Scope.TenantId is int current)
                entry.Entity.TenantId = current;

            if (entry.State == EntityState.Modified)
            {
                var prop = entry.Property(nameof(ITenantOwned.TenantId));
                if (prop.IsModified && !Equals(prop.OriginalValue, prop.CurrentValue))
                    throw new TenantViolationException("TenantId tidak boleh diubah.");
            }

            if (Scope.Bypass) continue;

            if (Scope.TenantId is not int scoped || entry.Entity.TenantId != scoped)
                throw new TenantViolationException(
                    $"Penulisan ditolak: {entry.Metadata.ClrType.Name} bukan milik tenant yang sedang aktif.");
        }
    }
}
