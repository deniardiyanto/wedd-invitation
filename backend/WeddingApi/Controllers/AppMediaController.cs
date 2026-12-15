using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Dtos;
using WeddingApi.Models;
using WeddingApi.Services;

namespace WeddingApi.Controllers;

[Route("api/app/invitations/{invitationId:int}")]
[EnableRateLimiting("upload")]
public class AppMediaController(
    AppDbContext db, TenantScope scope, IPhotoStorage storage, AuditService audit,
    IConfiguration config, ILogger<AppMediaController> logger) : InvitationControllerBase(db, scope)
{
    private const long MaxImageBytes = 8 * 1024 * 1024;
    private const long MaxAudioBytes = 10 * 1024 * 1024;

    // ---------- Galeri ----------

    [HttpGet("photos")]
    public async Task<IReadOnlyList<PhotoDto>> ListPhotos(int invitationId, CancellationToken ct) =>
        await Db.Photos.AsNoTracking().Where(p => p.InvitationId == invitationId)
            .OrderBy(p => p.SortOrder).ThenBy(p => p.Id)
            .Select(p => new PhotoDto(p.Id, p.Url, p.Caption, p.SortOrder)).ToListAsync(ct);

    [HttpPost("photos")]
    [RequestSizeLimit(12_000_000)]
    public async Task<ActionResult<PhotoDto>> UploadPhoto(int invitationId, IFormFile file, [FromForm] string? caption, CancellationToken ct)
    {
        var max = config.GetValue("Limits:MaxPhotosPerInvitation", 40);
        if (await Db.Photos.CountAsync(p => p.InvitationId == invitationId, ct) >= max)
            return Fail(409, $"Batas {max} foto galeri tercapai.");

        var stored = await SaveAsync(file, UploadKind.Image, invitationId, "gallery", ct);
        if (stored is null) return ValidationProblem(ModelState);

        var next = (await Db.Photos.Where(p => p.InvitationId == invitationId).MaxAsync(p => (int?)p.SortOrder, ct) ?? 0) + 1;
        var trimmed = caption?.Trim();
        var photo = new Photo
        {
            TenantId = TenantId, InvitationId = invitationId,
            Url = stored.Url, StorageKey = stored.Key, SortOrder = next,
            Caption = string.IsNullOrEmpty(trimmed) ? null : trimmed[..Math.Min(trimmed.Length, 200)]
        };
        Db.Photos.Add(photo);
        await Db.SaveChangesAsync(ct);
        return StatusCode(StatusCodes.Status201Created, new PhotoDto(photo.Id, photo.Url, photo.Caption, photo.SortOrder));
    }

    [HttpPut("photos/{id:int}")]
    public async Task<ActionResult<PhotoDto>> UpdatePhoto(int invitationId, int id, [FromBody] PhotoCaptionInput input, CancellationToken ct)
    {
        var p = await Db.Photos.FirstOrDefaultAsync(x => x.Id == id && x.InvitationId == invitationId, ct);
        if (p is null) return NotFound();
        p.Caption = string.IsNullOrWhiteSpace(input.Caption) ? null : input.Caption.Trim();
        await Db.SaveChangesAsync(ct);
        return new PhotoDto(p.Id, p.Url, p.Caption, p.SortOrder);
    }

    /// <summary>Urutan baru: array id foto sesuai urutan tampil. Id milik undangan lain diabaikan.</summary>
    [HttpPut("photos/reorder")]
    public async Task<IActionResult> Reorder(int invitationId, [FromBody] ReorderInput input, CancellationToken ct)
    {
        var photos = await Db.Photos.Where(p => p.InvitationId == invitationId).ToListAsync(ct);
        var order = input.Ids.Distinct().ToList();
        foreach (var p in photos)
        {
            var idx = order.IndexOf(p.Id);
            if (idx >= 0) p.SortOrder = idx + 1;
        }
        await Db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("photos/{id:int}")]
    public async Task<IActionResult> DeletePhoto(int invitationId, int id, CancellationToken ct)
    {
        var p = await Db.Photos.FirstOrDefaultAsync(x => x.Id == id && x.InvitationId == invitationId, ct);
        if (p is null) return NotFound();
        Db.Photos.Remove(p);
        audit.Log("photo.delete", nameof(Photo), p.Id);
        await Db.SaveChangesAsync(ct);
        try { await storage.DeleteAsync(p.StorageKey, ct); }
        catch (Exception ex) { logger.LogWarning(ex, "Gagal menghapus file {Key}", p.StorageKey); }
        return NoContent();
    }

    // ---------- Unggah umum (foto mempelai/cover, musik) ----------

    [HttpPost("uploads/image")]
    [RequestSizeLimit(12_000_000)]
    public async Task<ActionResult<object>> UploadImage(int invitationId, IFormFile file, CancellationToken ct)
    {
        var stored = await SaveAsync(file, UploadKind.Image, invitationId, "media", ct);
        return stored is null ? ValidationProblem(ModelState) : new { url = stored.Url };
    }

    [HttpPost("uploads/audio")]
    [RequestSizeLimit(12_000_000)]
    public async Task<ActionResult<object>> UploadAudio(int invitationId, IFormFile file, CancellationToken ct)
    {
        var stored = await SaveAsync(file, UploadKind.Audio, invitationId, "audio", ct);
        return stored is null ? ValidationProblem(ModelState) : new { url = stored.Url };
    }

    private async Task<StoredFile?> SaveAsync(IFormFile? file, UploadKind kind, int invitationId, string folder, CancellationToken ct)
    {
        var max = kind == UploadKind.Image ? MaxImageBytes : MaxAudioBytes;
        if (file is null || file.Length == 0)
        {
            ModelState.AddModelError("file", "File wajib diisi.");
            return null;
        }
        if (file.Length > max)
        {
            ModelState.AddModelError("file", $"Ukuran file maksimal {max / (1024 * 1024)} MB.");
            return null;
        }

        await using var stream = file.OpenReadStream();
        var header = new byte[12];
        var read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
        var detected = FileSniffer.Detect(header.AsSpan(0, read), kind);
        if (detected is null)
        {
            ModelState.AddModelError("file", kind == UploadKind.Image
                ? "Format tidak didukung. Gunakan JPG, PNG, atau WebP."
                : "Format tidak didukung. Gunakan MP3.");
            return null;
        }

        stream.Position = 0;
        // Folder per tenant dan undangan: memudahkan audit, kuota, dan penghapusan massal.
        return await storage.SaveAsync(stream, detected.Value.Extension, detected.Value.ContentType,
            $"t{TenantId}/i{invitationId}/{folder}", ct);
    }
}
