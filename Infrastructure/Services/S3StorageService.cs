using System;
using System.Threading.Tasks;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;
using Nexodus_Back.Core.Interfaces;
using Nexodus_Back.Infrastructure.Configuration;

namespace Nexodus_Back.Infrastructure.Services;

/// <summary>
/// Provides S3-compatible pre-signed or public CDN URL generation for Cloudflare R2, MinIO, and Amazon S3.
/// </summary>
public class S3StorageService(IAmazonS3 s3Client, IOptions<S3Options> options) : IStorageService
{
    private readonly IAmazonS3 _s3Client = s3Client ?? throw new ArgumentNullException(nameof(s3Client));
    private readonly S3Options _options = options?.Value ?? throw new ArgumentNullException(nameof(options));

    /// <summary>
    /// Builds an <see cref="AmazonS3Config"/> compatible with Cloudflare R2, MinIO, and AWSSDK.S3 v4.
    /// </summary>
    /// <param name="options">Configured S3/R2 storage options.</param>
    /// <returns>Configured <see cref="AmazonS3Config"/> instance.</returns>
    public static AmazonS3Config CreateClientConfig(S3Options options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var rawEndpoint = (options.ServiceUrl ?? string.Empty).Trim().TrimEnd('/');
        var normalizedEndpoint =
            rawEndpoint.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            rawEndpoint.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                ? rawEndpoint
                : $"https://{rawEndpoint}";

        return new AmazonS3Config
        {
            ServiceURL = normalizedEndpoint,
            ForcePathStyle = true,
            AuthenticationRegion = string.IsNullOrWhiteSpace(options.Region) ? "auto" : options.Region.Trim(),
            // Cloudflare R2 rejects or fails signatures on default AWSSDK.S3 v4 automatic CRC checksum headers.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
        };
    }

    public Task<string> GetFileUrlAsync(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return Task.FromResult(string.Empty);

        var normalizedKey = key.Trim().Replace('\\', '/').TrimStart('/');
        if (string.IsNullOrEmpty(normalizedKey) ||
            normalizedKey.Contains("..", StringComparison.Ordinal) ||
            HasControlChars(normalizedKey))
        {
            return Task.FromResult(string.Empty);
        }

        if (!string.IsNullOrWhiteSpace(_options.PublicUrl))
        {
            var baseUrl = _options.PublicUrl.Trim().TrimEnd('/');
            return Task.FromResult($"{baseUrl}/{normalizedKey}");
        }

        if (string.IsNullOrWhiteSpace(_options.BucketName))
            return Task.FromResult(string.Empty);

        // Quantize expiration to 2-hour UTC windows so identical pre-signed URLs remain cache-friendly.
        var now = DateTime.UtcNow;
        var windowStart = new DateTime(now.Year, now.Month, now.Day, now.Hour - (now.Hour % 2), 0, 0, DateTimeKind.Utc);
        var expires = windowStart.AddHours(4);

        var useHttp = _options.ServiceUrl.Trim().StartsWith("http://", StringComparison.OrdinalIgnoreCase);

        var request = new GetPreSignedUrlRequest
        {
            BucketName = _options.BucketName,
            Key = normalizedKey,
            Verb = HttpVerb.GET,
            Protocol = useHttp ? Protocol.HTTP : Protocol.HTTPS,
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
