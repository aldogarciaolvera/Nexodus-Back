using Nexodus_Back.Core.Entities;

namespace Nexodus_Back.Core.Interfaces;

/// <summary>
/// Generates JWT access tokens, secure refresh tokens, and deterministic token hashes.
/// </summary>
public interface IJwtProvider
{
    /// <summary>
    /// Generates a signed JWT access token for the specified user.
    /// </summary>
    string GenerateToken(User user);

    /// <summary>
    /// Generates a signed JWT access token using an explicit token identifier (<c>jti</c>).
    /// </summary>
    string GenerateToken(User user, string jwtId);

    /// <summary>
    /// Generates a cryptographically secure refresh token linked to a JWT identifier.
    /// </summary>
    RefreshToken GenerateRefreshToken(User user, string? jwtId = null);

    /// <summary>
    /// Computes a deterministic SHA-256 hash for safely persisting and looking up refresh tokens.
    /// </summary>
    string HashRefreshToken(string rawToken);
}
