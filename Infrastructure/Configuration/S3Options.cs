using System.ComponentModel.DataAnnotations;

namespace Nexodus_Back.Infrastructure.Configuration;

/// <summary>
/// Strongly-typed configuration options for S3-compatible object storage (Cloudflare R2 / MinIO / Amazon S3).
/// </summary>
public class S3Options
{
    public const string SectionName = "S3";

    [Required(ErrorMessage = "S3 AccessKey is required.")]
    public string AccessKey { get; set; } = string.Empty;

    [Required(ErrorMessage = "S3 SecretKey is required.")]
    public string SecretKey { get; set; } = string.Empty;

    [Required(ErrorMessage = "S3 ServiceUrl / Endpoint is required.")]
    public string ServiceUrl { get; set; } = string.Empty;

    [Required(ErrorMessage = "S3 BucketName is required.")]
    public string BucketName { get; set; } = "nexodus";

    /// <summary>
    /// SigV4 authentication region. Cloudflare R2 requires "auto" (or a location hint like "wnam"/"weur").
    /// </summary>
    [Required(ErrorMessage = "S3 Region is required.")]
    public string Region { get; set; } = "auto";

    /// <summary>
    /// Optional public base URL (e.g. Cloudflare R2 Custom Domain or r2.dev URL) to bypass pre-signed S3 URLs.
    /// </summary>
    public string? PublicUrl { get; set; }
}
