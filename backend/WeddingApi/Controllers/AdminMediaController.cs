using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using WeddingApi.Data;
using WeddingApi.Dtos;
using WeddingApi.Models;
using WeddingApi.Services;

namespace WeddingApi.Controllers;

[ApiController, Authorize(Policy = "Admin")]
[Route("api/admin")]
[EnableRateLimiting("upload")]
public class AdminMediaController(AppDbContext db, IPhotoStorage storage) : ControllerBase
{
    private const long MaxImageBytes = 8 * 1024 * 1024;
    private const long MaxAudioBytes = 10 * 1024 * 1024;

    // ---------- Galeri ----------

    [HttpGet("photos")]
    public async Task<IReadOnlyList<PhotoDto>> ListPhotos(CancellationToken ct) =>
        await db.Photos.AsNoTracking().OrderBy(p => p.SortOrder).ThenBy(p => p.Id)
            .Select(p => new PhotoDto(p.Id, p.Url, p.Caption, p.SortOrder)).ToListAsync(ct);

    [HttpPost("photos")]
    [RequestSizeLimit(12_000_000)]
    public async Task<ActionResult<PhotoDto>> UploadPhoto(IFormFile file, [FromForm] string? caption, CancellationToken ct)
    {
        var stored = await SaveAsync(file, UploadKind.Image, "gallery", ct);
        if (stored is null) return ValidationProblem(ModelState);

        var next = (await db.Photos.MaxAsync(p => (int?)p.SortOrder, ct) ?? 0) + 1;
        var photo = new Photo
        {
            Url = stored.Url, StorageKey = stored.Key, SortOrder = next,
            Caption = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim()[..Math.Min(caption.Trim().Length, 200)]
        };
        db.Photos.Add(photo);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(ListPhotos), new PhotoDto(photo.Id, photo.Url, photo.Caption, photo.SortOrder));
    }

    [HttpPut("photos/{id:int}")]
    public async Task<ActionResult<PhotoDto>> UpdatePhoto(int id, [FromBody] PhotoCaptionInput input, CancellationToken ct)
    {
        var p = await db.Photos.FindAsync([id], ct);
        if (p is null) return NotFound();
        p.Caption = string.IsNullOrWhiteSpace(input.Caption) ? null : input.Caption.Trim();
        await db.SaveChangesAsync(ct);
        return new PhotoDto(p.Id, p.Url, p.Caption, p.SortOrder);
    }

    /// <summary>Urutan baru: array id foto sesuai urutan tampil.</summary>
    [HttpPut("photos/reorder")]
    public async Task<IActionResult> Reorder([FromBody] ReorderInput input, CancellationToken ct)
    {
        var photos = await db.Photos.ToListAsync(ct);
        var order = input.Ids.Distinct().ToList();
        foreach (var p in photos)
        {
            var idx = order.IndexOf(p.Id);
            if (idx >= 0) p.SortOrder = idx + 1;
        }
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("photos/{id:int}")]
    public async Task<IActionResult> DeletePhoto(int id, CancellationToken ct)
    {
        var p = await db.Photos.FindAsync([id], ct);
        if (p is null) return NotFound();
        db.Photos.Remove(p);
        await db.SaveChangesAsync(ct);
        try { await storage.DeleteAsync(p.StorageKey, ct); }
        catch (Exception ex) { HttpContext.RequestServices.GetRequiredService<ILogger<AdminMediaController>>().LogWarning(ex, "Gagal menghapus file {Key}", p.StorageKey); }
        return NoContent();
    }

    // ---------- Unggah umum (foto cover/mempelai, musik) ----------

    [HttpPost("uploads/image")]
    [RequestSizeLimit(12_000_000)]
    public async Task<ActionResult<object>> UploadImage(IFormFile file, CancellationToken ct)
    {
        var stored = await SaveAsync(file, UploadKind.Image, "media", ct);
        return stored is null ? ValidationProblem(ModelState) : new { url = stored.Url };
    }

    [HttpPost("uploads/audio")]
    [RequestSizeLimit(12_000_000)]
    public async Task<ActionResult<object>> UploadAudio(IFormFile file, CancellationToken ct)
    {
        var stored = await SaveAsync(file, UploadKind.Audio, "audio", ct);
        return stored is null ? ValidationProblem(ModelState) : new { url = stored.Url };
    }

    private async Task<StoredFile?> SaveAsync(IFormFile? file, UploadKind kind, string folder, CancellationToken ct)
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
        return await storage.SaveAsync(stream, detected.Value.Extension, detected.Value.ContentType, folder, ct);
    }
}
