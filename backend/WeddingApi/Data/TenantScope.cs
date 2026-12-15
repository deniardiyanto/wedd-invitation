namespace WeddingApi.Data;

/// <summary>
/// Konteks akses per-request (scoped). Menentukan data tenant mana yang boleh dilihat/ditulis AppDbContext.
/// Bawaan GAGAL-TERTUTUP: TenantId kosong dan Bypass=false berarti query data tenant tidak mengembalikan apa pun
/// dan penulisan ditolak. Hanya filter pada jalur yang sudah diautentikasi/diperiksa yang mengisinya.
/// </summary>
public class TenantScope
{
    /// <summary>Tenant dari token yang sudah diverifikasi terhadap tabel Membership.</summary>
    public int? TenantId { get; set; }
    public int? UserId { get; set; }

    /// <summary>
    /// Melewati pembatasan tenant. Hanya untuk: endpoint publik (data dicari lewat slug undangan terbit),
    /// panel Super Admin, dan proses seed saat startup.
    /// </summary>
    public bool Bypass { get; set; }
}

/// <summary>Dilempar saat kode mencoba menulis data milik tenant lain.</summary>
public class TenantViolationException(string message) : InvalidOperationException(message);
