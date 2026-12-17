using Microsoft.Extensions.Options;
using Moq;
using Nexodus_Back.Application.DTOs.Auth;
using Nexodus_Back.Application.DTOs.User;
using Nexodus_Back.Application.Services;
using Nexodus_Back.Core.Entities;
using Nexodus_Back.Core.Exceptions;
using Nexodus_Back.Core.Interfaces;
using Nexodus_Back.Infrastructure.Configuration;
using Nexodus_Back.Infrastructure.Security;

namespace Nexodus_Back.Tests;

[Trait("Category", "AuthAndSecurity")]
public class AuthAndUserServiceTests
{
    private static JwtProvider CreateRealJwtProvider() =>
        new(Options.Create(new JwtOptions
        {
            Secret = "0123456789abcdef0123456789abcdef",
            Issuer = "NexodusTests",
            Audience = "NexodusMobile",
            ExpirationMinutes = 60
        }));

    [Fact]
    public async Task LoginAsync_ValidCredentials_StoresHashedRefreshTokenAndReturnsRawToken()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var user = new User
        {
            Id = userId,
            Username = "patron",
            Email = "patron@nexodus.app",
            PasswordHash = "hashed",
            Role = "User"
        };

        var userRepo = new Mock<IUserRepository>();
        var passwordHasher = new Mock<IPasswordHasher>();
        var realJwtProvider = CreateRealJwtProvider();

        userRepo.Setup(r => r.GetByEmailAsync("patron@nexodus.app", It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        passwordHasher.Setup(h => h.Verify("Secret123!", "hashed")).Returns(true);

        RefreshToken? stored = null;
        userRepo.Setup(r => r.AddRefreshTokenAsync(It.IsAny<RefreshToken>(), It.IsAny<CancellationToken>()))
            .Callback<RefreshToken, CancellationToken>((rt, _) => stored = rt)
            .ReturnsAsync((RefreshToken rt, CancellationToken _) => rt);

        var service = new AuthService(userRepo.Object, passwordHasher.Object, realJwtProvider);

        // Act
        var response = await service.LoginAsync(new LoginRequest
        {
            Email = "  PATRON@nexodus.app ",
            Password = "Secret123!"
        });

        // Assert
        Assert.NotNull(stored);
        Assert.False(string.IsNullOrWhiteSpace(response.RefreshToken));
        Assert.NotEqual(response.RefreshToken, stored!.Token);
        Assert.Equal(realJwtProvider.HashRefreshToken(response.RefreshToken), stored.Token);
        Assert.False(string.IsNullOrWhiteSpace(stored.JwtId));
    }

    [Fact]
    public async Task RefreshTokenAsync_WhenTokenAlreadyUsed_RevokesAllUserTokensAndThrowsUnauthorized()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var rawRefresh = "raw-replayed-token";
        var realJwtProvider = CreateRealJwtProvider();
        var hashedRefresh = realJwtProvider.HashRefreshToken(rawRefresh);

        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetRefreshTokenAsync(hashedRefresh, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Token = hashedRefresh,
                Used = true,
                Invalidated = false,
                ExpiryDate = DateTime.UtcNow.AddDays(3)
            });

        var service = new AuthService(userRepo.Object, Mock.Of<IPasswordHasher>(), realJwtProvider);

        // Act & Assert
        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = rawRefresh }));

        userRepo.Verify(r => r.RevokeAllUserRefreshTokensAsync(userId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RefreshTokenAsync_WhenAtomicMarkFails_ThrowsUnauthorized()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var tokenId = Guid.NewGuid();
        var rawRefresh = "raw-raced-token";
        var realJwtProvider = CreateRealJwtProvider();
        var hashedRefresh = realJwtProvider.HashRefreshToken(rawRefresh);

        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetRefreshTokenAsync(hashedRefresh, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RefreshToken
            {
                Id = tokenId,
                UserId = userId,
                Token = hashedRefresh,
                Used = false,
                Invalidated = false,
                ExpiryDate = DateTime.UtcNow.AddDays(3),
                User = new User { Id = userId, Username = "patron", Email = "p@n.app" }
            });
        userRepo.Setup(r => r.TryMarkRefreshTokenUsedAsync(tokenId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var service = new AuthService(userRepo.Object, Mock.Of<IPasswordHasher>(), realJwtProvider);

        // Act & Assert
        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            service.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = rawRefresh }));
    }

    [Fact]
    public async Task LogoutAsync_HashesRawTokenBeforeLookingUpAndInvalidating()
    {
        // Arrange
        var rawRefresh = "raw-logout-token";
        var realJwtProvider = CreateRealJwtProvider();
        var hashed = realJwtProvider.HashRefreshToken(rawRefresh);
        var storedToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            Token = hashed,
            Used = false,
            Invalidated = false
        };

        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetRefreshTokenAsync(hashed, It.IsAny<CancellationToken>())).ReturnsAsync(storedToken);

        var service = new AuthService(userRepo.Object, Mock.Of<IPasswordHasher>(), realJwtProvider);

        // Act
        await service.LogoutAsync(rawRefresh);

        // Assert
        Assert.True(storedToken.Used);
        Assert.True(storedToken.Invalidated);
        userRepo.Verify(r => r.UpdateRefreshTokenAsync(storedToken, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateUserAsync_NormalizesAndLowercasesEmail()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var user = new User
        {
            Id = userId,
            Username = "oldname",
            Email = "old@nexodus.app",
            Weight = 70,
            Height = 1.75
        };

        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        userRepo.Setup(r => r.GetByEmailAsync("new.email@nexodus.app", It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);
        userRepo.Setup(r => r.GetByUsernameAsync("newname", It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);

        var service = new UserService(userRepo.Object);

        // Act
        var updated = await service.UpdateUserAsync(userId.ToString(), new UpdateUserRequest
        {
            Username = " newname ",
            Email = "  NEW.EMAIL@NEXODUS.APP  ",
            Weight = 75,
            Height = 1.75
        });

        // Assert
        Assert.Equal("new.email@nexodus.app", updated.Email);
        Assert.Equal("newname", updated.Username);
        Assert.Equal("new.email@nexodus.app", user.Email);
    }

    [Fact]
    public void JwtProvider_HashRefreshToken_IsDeterministicSha256Hex()
    {
        var provider = CreateRealJwtProvider();
        var hash1 = provider.HashRefreshToken("sample-token");
        var hash2 = provider.HashRefreshToken("sample-token");

        Assert.Equal(hash1, hash2);
        Assert.Equal(64, hash1.Length);
    }
}
