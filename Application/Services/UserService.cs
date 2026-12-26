using System;
using System.Threading;
using System.Threading.Tasks;
using Nexodus_Back.Application.DTOs.User;
using Nexodus_Back.Application.Interfaces;
using Nexodus_Back.Core.Exceptions;
using Nexodus_Back.Core.Interfaces;

namespace Nexodus_Back.Application.Services;

/// <summary>
/// Provides user profile retrieval and modification operations.
/// </summary>
public class UserService(IUserRepository userRepository) : IUserService
{
    private readonly IUserRepository _userRepository = userRepository ?? throw new ArgumentNullException(nameof(userRepository));

    public async Task<UserResponse> GetCurrentUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(userId, out var parsedId))
        {
            throw new UnauthorizedException("ID de usuario inválido.");
        }

        var user = await _userRepository.GetByIdAsync(parsedId, cancellationToken);
        if (user == null)
        {
            throw new NotFoundException("Usuario no encontrado.");
        }

        return MapToResponse(user);
    }

    public async Task<UserResponse> UpdateUserAsync(string userId, UpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(userId, out var parsedId))
        {
            throw new UnauthorizedException("ID de usuario inválido.");
        }

        var user = await _userRepository.GetByIdAsync(parsedId, cancellationToken);
        if (user == null)
        {
            throw new NotFoundException("Usuario no encontrado.");
        }

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var trimmedUsername = request.Username.Trim();

        if (!string.Equals(user.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase))
        {
            var existingEmail = await _userRepository.GetByEmailAsync(normalizedEmail, cancellationToken);
            if (existingEmail != null && existingEmail.Id != user.Id)
            {
                throw new ConflictException("El correo ya está registrado.");
            }
        }

        if (!string.Equals(user.Username, trimmedUsername, StringComparison.Ordinal))
        {
            var existingUsername = await _userRepository.GetByUsernameAsync(trimmedUsername, cancellationToken);
            if (existingUsername != null && existingUsername.Id != user.Id)
            {
                throw new ConflictException("El nombre de usuario ya está en uso.");
            }
        }

        user.Username = trimmedUsername;
        user.Email = normalizedEmail;
        user.PhoneNumber = request.PhoneNumber?.Trim();
        user.Weight = request.Weight;
        user.Height = request.Height;
        if (request.Dieta.HasValue)
        {
            user.Dieta = request.Dieta.Value;
        }
        user.UpdatedAt = DateTime.UtcNow;

        await _userRepository.UpdateAsync(user, cancellationToken);

        return MapToResponse(user);
    }

    private static UserResponse MapToResponse(Core.Entities.User user) => new()
    {
        Username = user.Username,
        Email = user.Email,
        PhoneNumber = user.PhoneNumber,
        Weight = user.Weight,
        Height = user.Height,
        Dieta = user.Dieta
    };
}
