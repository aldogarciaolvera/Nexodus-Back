using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nexodus_Back.Application.DTOs.Gamification;

namespace Nexodus_Back.Application.Interfaces;

/// <summary>
/// Provides streak tracking, NXP leveling, Cypher economy, and vault operations for gamification.
/// </summary>
public interface IGamificationService
{
    /// <summary>
    /// Retrieves and evaluates the current gamification status for the specified user.
    /// </summary>
    /// <param name="userId">The user's unique identifier.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The evaluated gamification status DTO.</returns>
    Task<GamificationStatusDto> GetStatusAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Records a user activity, updating streak state, NXP total, tier promotions, and milestone rewards.
    /// </summary>
    /// <param name="userId">The user's unique identifier.</param>
    /// <param name="activityType">Logical activity source identifier.</param>
    /// <param name="baseNxp">Base NXP awarded before streak multiplier.</param>
    /// <param name="bonusNxp">Flat bonus NXP added after streak multiplier.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The updated gamification status DTO.</returns>
    Task<GamificationStatusDto> RecordActivityAsync(Guid userId, string activityType, int baseNxp = 10, int bonusNxp = 0, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates the user's scheduled rest days that protect streaks from resetting.
    /// </summary>
    /// <param name="userId">The user's unique identifier.</param>
    /// <param name="restDays">Day names (Monday–Sunday) configured as rest days.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The updated gamification status DTO.</returns>
    Task<GamificationStatusDto> UpdateRestDaysAsync(Guid userId, List<string> restDays, CancellationToken cancellationToken = default);

    /// <summary>
    /// Restores a broken streak using an available freeze shield or Cyphers.
    /// </summary>
    /// <param name="userId">The user's unique identifier.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The streak restoration outcome DTO.</returns>
    Task<StreakRestoreResultDto> RestoreStreakAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Purchases a gamification vault item using the user's Cyphers balance.
    /// </summary>
    /// <param name="userId">The user's unique identifier.</param>
    /// <param name="itemType">The item identifier to purchase.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The purchase result DTO.</returns>
    Task<VaultPurchaseResultDto> PurchaseVaultItemAsync(Guid userId, string itemType, CancellationToken cancellationToken = default);
}

