using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Nexodus_Back.Core.Entities;
using Nexodus_Back.Core.Exceptions;
using Nexodus_Back.Core.Interfaces;
using Nexodus_Back.Infrastructure.Configuration;

namespace Nexodus_Back.Infrastructure.Security;

/// <summary>
/// Generates JSON Web Tokens (JWT) and cryptographically secure refresh tokens.
/// </summary>
public class JwtProvider(IOptions<JwtOptions> options) : IJwtProvider
{
    private readonly JwtOptions _options = options?.Value ?? throw new ArgumentNullException(nameof(options));

    public string GenerateToken(User user)
    {
        return GenerateToken(user, Guid.NewGuid().ToString());
    }

    public string GenerateToken(User user, string jwtId)
    {
        if (string.IsNullOrWhiteSpace(_options.Secret))
        {
            throw new UnauthorizedException("La configuración de seguridad JWT no está disponible en el servidor.");
        }

        var key = Encoding.UTF8.GetBytes(_options.Secret);
        if (key.Length < 32)
        {
            throw new UnauthorizedException("La configuración de seguridad JWT es insuficiente en el servidor.");
        }

        var tokenHandler = new JwtSecurityTokenHandler();
        var jti = string.IsNullOrWhiteSpace(jwtId) ? Guid.NewGuid().ToString() : jwtId;

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.Role, user.Role),
                new Claim(JwtRegisteredClaimNames.Jti, jti)
            ]),
            Expires = DateTime.UtcNow.AddMinutes(_options.ExpirationMinutes),
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
        };

        var token = tokenHandler.CreateToken(tokenDescriptor);
        return tokenHandler.WriteToken(token);
    }

    public RefreshToken GenerateRefreshToken(User user, string? jwtId = null)
    {
        var randomNumber = new byte[32];
        RandomNumberGenerator.Fill(randomNumber);

        return new RefreshToken
        {
            Token = Convert.ToBase64String(randomNumber),
            JwtId = string.IsNullOrWhiteSpace(jwtId) ? Guid.NewGuid().ToString() : jwtId,
            CreationDate = DateTime.UtcNow,
            ExpiryDate = DateTime.UtcNow.AddMonths(1),
            Used = false,
            Invalidated = false,
            UserId = user.Id
        };
    }

    public string HashRefreshToken(string rawToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
            return string.Empty;

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken.Trim()));
        return Convert.ToHexString(bytes);
    }
}
