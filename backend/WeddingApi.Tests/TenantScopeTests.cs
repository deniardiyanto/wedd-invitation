using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Models;
using Xunit;

namespace WeddingApi.Tests;

/// <summary>
/// Menguji lapisan isolasi di AppDbContext (query filter, guard SaveChanges, FK komposit)
/// langsung terhadap SQLite in-memory, tanpa HTTP.
/// </summary>
public class TenantScopeTests : IDisposable
{
    private readonly SqliteConnection _conn = new("Data Source=:memory:");
    private readonly int _tenantA, _tenantB, _invA, _invB;

    public TenantScopeTests()
    {
        _conn.Open();
        using (var pragma = _conn.CreateCommand())
        {
            pragma.CommandText = "PRAGMA foreign_keys = ON;"; // koneksi dibuka di luar EF, aktifkan eksplisit
            pragma.ExecuteNonQuery();
        }

        using var db = Create(new TenantScope { Bypass = true });
        db.Database.EnsureCreated();

        var a = new Tenant { Name = "A" };
        var b = new Tenant { Name = "B" };
        db.Tenants.AddRange(a, b);
        db.SaveChanges();

        var ia = new Invitation { TenantId = a.Id, Slug = "undangan-a", Title = "A" };
        var ib = new Invitation { TenantId = b.Id, Slug = "undangan-b", Title = "B" };
        db.Invitations.AddRange(ia, ib);
        db.SaveChanges();

        db.Guests.Add(new Guest { TenantId = a.Id, InvitationId = ia.Id, Name = "Tamu A", Slug = "aaaaaaaaaaaa" });
        db.Guests.Add(new Guest { TenantId = b.Id, InvitationId = ib.Id, Name = "Tamu B", Slug = "bbbbbbbbbbbb" });
        db.SaveChanges();

        (_tenantA, _tenantB, _invA, _invB) = (a.Id, b.Id, ia.Id, ib.Id);
    }

    private AppDbContext Create(TenantScope scope) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options, scope);

    public void Dispose() => _conn.Dispose();

    [Fact]
    public async Task NoScope_FailsClosed_SeesNothing()
    {
        await using var db = Create(new TenantScope());
        Assert.Equal(0, await db.Invitations.CountAsync());
        Assert.Equal(0, await db.Guests.CountAsync());
        Assert.Equal(0, await db.Settings.CountAsync());
    }

    [Fact]
    public async Task TenantScope_SeesOnlyOwnRows()
    {
        await using var db = Create(new TenantScope { TenantId = _tenantA });
        var inv = await db.Invitations.ToListAsync();
        Assert.Single(inv);
        Assert.Equal(_invA, inv[0].Id);
        Assert.Equal("Tamu A", (await db.Guests.SingleAsync()).Name);
    }

    [Fact]
    public async Task TenantScope_CannotFetchOtherTenantRowById()
    {
        await using var db = Create(new TenantScope { TenantId = _tenantA });
        Assert.Null(await db.Invitations.FirstOrDefaultAsync(i => i.Id == _invB));
        Assert.Null(await db.Guests.FirstOrDefaultAsync(g => g.InvitationId == _invB));
    }

    [Fact]
    public async Task Bypass_SeesEverything()
    {
        await using var db = Create(new TenantScope { Bypass = true });
        Assert.Equal(2, await db.Invitations.CountAsync());
        Assert.Equal(2, await db.Guests.CountAsync());
    }

    [Fact]
    public async Task ExecuteDelete_RespectsTenantFilter()
    {
        await using var db = Create(new TenantScope { TenantId = _tenantA });
        var deleted = await db.Guests.Where(g => g.InvitationId == _invB).ExecuteDeleteAsync();
        Assert.Equal(0, deleted);

        await using var check = Create(new TenantScope { Bypass = true });
        Assert.Equal(2, await check.Guests.CountAsync());
    }

    [Fact]
    public async Task Write_ForOtherTenant_IsRejected()
    {
        await using var db = Create(new TenantScope { TenantId = _tenantA });
        db.Guests.Add(new Guest { TenantId = _tenantB, InvitationId = _invB, Name = "Penyusup", Slug = "cccccccccccc" });
        await Assert.ThrowsAsync<TenantViolationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Write_WithoutAnyScope_IsRejected()
    {
        await using var db = Create(new TenantScope());
        db.Guests.Add(new Guest { TenantId = _tenantA, InvitationId = _invA, Name = "X", Slug = "dddddddddddd" });
        await Assert.ThrowsAsync<TenantViolationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task NewRow_GetsActiveTenantAutomatically()
    {
        await using var db = Create(new TenantScope { TenantId = _tenantA });
        var guest = new Guest { InvitationId = _invA, Name = "Baru", Slug = "eeeeeeeeeeee" }; // TenantId tidak diisi
        db.Guests.Add(guest);
        await db.SaveChangesAsync();
        Assert.Equal(_tenantA, guest.TenantId);
    }

    [Fact]
    public async Task ChangingTenantId_IsRejected()
    {
        await using var db = Create(new TenantScope { TenantId = _tenantA });
        var guest = await db.Guests.SingleAsync();
        guest.TenantId = _tenantB;
        await Assert.ThrowsAsync<TenantViolationException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Database_RejectsChildPointingToAnotherTenantsInvitation()
    {
        // Bahkan dengan Bypass (mis. bug di jalur publik), FK komposit (InvitationId, TenantId) menolaknya di database.
        await using var db = Create(new TenantScope { Bypass = true });
        db.Guests.Add(new Guest { TenantId = _tenantA, InvitationId = _invB, Name = "Silang", Slug = "ffffffffffff" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task GuestSlug_IsUniquePerInvitationOnly()
    {
        await using var db = Create(new TenantScope { Bypass = true });
        // Slug yang sama di undangan lain boleh...
        db.Guests.Add(new Guest { TenantId = _tenantB, InvitationId = _invB, Name = "Sama", Slug = "aaaaaaaaaaaa" });
        await db.SaveChangesAsync();
        // ...tetapi tidak di undangan yang sama.
        db.Guests.Add(new Guest { TenantId = _tenantA, InvitationId = _invA, Name = "Duplikat", Slug = "aaaaaaaaaaaa" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
