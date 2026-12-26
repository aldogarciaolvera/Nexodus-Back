using System.ComponentModel.DataAnnotations;

namespace Nexodus_Back.Infrastructure.Configuration;

/// <summary>
/// Strongly-typed configuration options for JWT token generation and validation.
/// </summary>
public class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required(ErrorMessage = "JWT Secret is required.")]
    [MinLength(32, ErrorMessage = "JWT Secret must be at least 32 characters.")]
    public string Secret { get; set; } = string.Empty;

    [Required(ErrorMessage = "JWT Issuer is required.")]
    public string Issuer { get; set; } = string.Empty;

    [Required(ErrorMessage = "JWT Audience is required.")]
    public string Audience { get; set; } = string.Empty;

    [Range(1, 1440, ErrorMessage = "JWT ExpirationMinutes must be between 1 and 1440.")]
    public int ExpirationMinutes { get; set; } = 60;
}
