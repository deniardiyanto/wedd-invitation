using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;

namespace WeddingApi.Services;

public record StoredFile(string Key, string Url);

public interface IPhotoStorage
{
    Task<StoredFile> SaveAsync(Stream content, string extension, string contentType, string folder, CancellationToken ct);
    Task DeleteAsync(string key, CancellationToken ct);
}

/// <summary>Penyimpanan di disk lokal. Cocok untuk pengembangan; di PaaS disk bersifat sementara, gunakan S3/R2.</summary>
public class LocalPhotoStorage : IPhotoStorage
{
    private readonly string _root;
    private readonly string _publicBase;

    public LocalPhotoStorage(IConfiguration config, IWebHostEnvironment env)
    {
        var path = config["Storage:Local:Path"] ?? "uploads";
        _root = Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(env.ContentRootPath, path));
        _publicBase = (config["Storage:Local:PublicBaseUrl"] ?? "").TrimEnd('/');
        Directory.CreateDirectory(_root);
    }

    public string Root => _root;

    public async Task<StoredFile> SaveAsync(Stream content, string extension, string contentType, string folder, CancellationToken ct)
    {
        var key = $"{folder}/{Guid.NewGuid():N}{extension}";
        var full = SafePath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await using var fs = File.Create(full);
        await content.CopyToAsync(fs, ct);
        return new StoredFile(key, $"{_publicBase}/uploads/{key}");
    }

    public Task DeleteAsync(string key, CancellationToken ct)
    {
        var full = SafePath(key);
        if (File.Exists(full)) File.Delete(full);
        return Task.CompletedTask;
    }

    // Mencegah path traversal: hasil akhir harus tetap di dalam folder root.
    private string SafePath(string key)
    {
        var full = Path.GetFullPath(Path.Combine(_root, key));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Kunci storage tidak valid.");
        return full;
    }
}

/// <summary>Penyimpanan S3-compatible (Cloudflare R2, AWS S3, Backblaze B2, MinIO, dll).</summary>
public class S3PhotoStorage : IPhotoStorage
{
    private readonly IAmazonS3 _s3;
    private readonly string _bucket;
    private readonly string _publicBase;

    public S3PhotoStorage(IConfiguration config)
    {
        var section = config.GetSection("Storage:S3");
        _bucket = section["Bucket"] ?? throw new InvalidOperationException("Storage:S3:Bucket belum diisi.");
        _publicBase = (section["PublicBaseUrl"] ?? throw new InvalidOperationException("Storage:S3:PublicBaseUrl belum diisi.")).TrimEnd('/');

        var s3Config = new AmazonS3Config
        {
            ServiceURL = section["ServiceUrl"],
            ForcePathStyle = true,
            AuthenticationRegion = section["Region"] ?? "auto",
            // Cloudflare R2 belum mendukung checksum default SDK baru; hitung hanya bila diwajibkan.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
        };
        _s3 = new AmazonS3Client(new BasicAWSCredentials(section["AccessKey"], section["SecretKey"]), s3Config);
    }

    public async Task<StoredFile> SaveAsync(Stream content, string extension, string contentType, string folder, CancellationToken ct)
    {
        var key = $"{folder}/{Guid.NewGuid():N}{extension}";
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        buffer.Position = 0;

        var request = new PutObjectRequest
        {
            BucketName = _bucket,
            Key = key,
            InputStream = buffer,
            ContentType = contentType,
            DisablePayloadSigning = true
        };
        request.Headers.CacheControl = "public, max-age=31536000, immutable";
        await _s3.PutObjectAsync(request, ct);
        return new StoredFile(key, $"{_publicBase}/{key}");
    }

    public Task DeleteAsync(string key, CancellationToken ct) =>
        _s3.DeleteObjectAsync(_bucket, key, ct);
}
