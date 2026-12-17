using System;
using System.Threading.Tasks;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using Nexodus_Back.Core.Interfaces;
using Nexodus_Back.Infrastructure.Configuration;

namespace Nexodus_Back.Infrastructure.Services;

/// <summary>
/// Provides S3 pre-signed URL generation and object storage interaction using an injected IAmazonS3 client.
/// </summary>
public class S3StorageService(IAmazonS3 s3Client, IOptions<S3Options> options) : IStorageService
{
    private readonly IAmazonS3 _s3Client = s3Client ?? throw new ArgumentNullException(nameof(s3Client));
    private readonly S3Options _options = options?.Value ?? throw new ArgumentNullException(nameof(options));

    public Task<string> GetFileUrlAsync(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(_options.BucketName))
            return Task.FromResult(string.Empty);

        var normalizedKey = key.Trim().Replace('\\', '/').TrimStart('/');
        if (string.IsNullOrEmpty(normalizedKey) ||
            normalizedKey.Contains("..", StringComparison.Ordinal) ||
            HasControlChars(normalizedKey))
        {
            return Task.FromResult(string.Empty);
        }

        // Quantize expiration to 2-hour UTC windows so identical pre-signed URLs remain cache-friendly.
        var now = DateTime.UtcNow;
        var windowStart = new DateTime(now.Year, now.Month, now.Day, now.Hour - (now.Hour % 2), 0, 0, DateTimeKind.Utc);
        var expires = windowStart.AddHours(4);

        var request = new GetPreSignedUrlRequest
        {
            BucketName = _options.BucketName,
            Key = normalizedKey,
            Expires = expires
        };

        string url = _s3Client.GetPreSignedURL(request);
        return Task.FromResult(url);
    }

    private static bool HasControlChars(string value)
    {
        foreach (var ch in value)
        {
            if (char.IsControl(ch))
                return true;
        }

        return false;
    }
}
