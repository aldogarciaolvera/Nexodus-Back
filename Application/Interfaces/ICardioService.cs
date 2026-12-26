using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nexodus_Back.Application.DTOs;

namespace Nexodus_Back.Application.Interfaces;

/// <summary>
/// Provides persistence and querying operations for dedicated cardio sessions.
/// </summary>
public interface ICardioService
{
    /// <summary>
    /// Saves a completed cardio session with optional segment breakdown for the authenticated user.
    /// </summary>
    /// <param name="userId">The authenticated user's unique identifier.</param>
    /// <param name="dto">The cardio session payload.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The persisted cardio session DTO.</returns>
    Task<CardioSessionDto> SaveSessionAsync(Guid userId, SaveCardioSessionDto dto, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves recent cardio sessions for the specified user.
    /// </summary>
    /// <param name="userId">The user's unique identifier.</param>
    /// <param name="limit">Maximum number of sessions to return.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>A list of cardio session DTOs ordered from newest to oldest.</returns>
    Task<List<CardioSessionDto>> GetUserSessionsAsync(Guid userId, int limit = 20, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a user-owned cardio session by its identifier.
    /// </summary>
    /// <param name="id">The cardio session identifier.</param>
    /// <param name="userId">The owner's user identifier.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task DeleteSessionAsync(Guid id, Guid userId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Generates structured AI cardio training plans tailored to the user.
/// </summary>
public interface ICardioAiService
{
    /// <summary>
    /// Generates a personalized cardio plan using Gemini AI.
    /// </summary>
    /// <param name="userId">The authenticated user's identifier.</param>
    /// <param name="request">Cardio goal, modality, and duration preferences.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The AI-generated cardio plan DTO.</returns>
    Task<GeneratedAiCardioPlanDto> GenerateCardioPlanAsync(Guid userId, GenerateAiCardioRequestDto request, CancellationToken cancellationToken = default);
}
