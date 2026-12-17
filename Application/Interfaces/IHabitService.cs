using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nexodus_Back.Application.DTOs.Habit;

namespace Nexodus_Back.Application.Interfaces;

/// <summary>
/// Provides habit management, check-ins, streak calculation, history analytics, and auto-completion triggers.
/// </summary>
public interface IHabitService
{
    /// <summary>
    /// Creates a new tracked habit for the specified user.
    /// </summary>
    /// <param name="userId">The owner's user identifier.</param>
    /// <param name="dto">The habit configuration payload.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The created habit DTO.</returns>
    Task<HabitDto> CreateHabitAsync(Guid userId, CreateHabitDto dto, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves habits belonging to the user along with recent completion history.
    /// </summary>
    /// <param name="userId">The owner's user identifier.</param>
    /// <param name="includeArchived">Whether to include archived habits.</param>
    /// <param name="recentDays">Number of recent days to include in summary cells (1–365).</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The user's habits with today's status and recent history.</returns>
    Task<IEnumerable<HabitDto>> GetHabitsAsync(Guid userId, bool includeArchived = false, int recentDays = 60, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a single habit owned by the user.
    /// </summary>
    /// <param name="userId">The owner's user identifier.</param>
    /// <param name="id">The habit identifier.</param>
    /// <param name="recentDays">Number of recent days to include in summary cells (1–365).</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The matching habit DTO, or <see langword="null"/> if not found.</returns>
    Task<HabitDto?> GetHabitByIdAsync(Guid userId, Guid id, int recentDays = 60, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates an existing user habit and recalculates streaks.
    /// </summary>
    /// <param name="userId">The owner's user identifier.</param>
    /// <param name="id">The habit identifier.</param>
    /// <param name="dto">The updated habit payload.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The updated habit DTO.</returns>
    Task<HabitDto> UpdateHabitAsync(Guid userId, Guid id, UpdateHabitDto dto, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a user-owned habit by its identifier.
    /// </summary>
    /// <param name="userId">The owner's user identifier.</param>
    /// <param name="id">The habit identifier.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task DeleteHabitAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Records or toggles a habit completion entry and updates streak and gamification progress.
    /// </summary>
    /// <param name="userId">The owner's user identifier.</param>
    /// <param name="habitId">The habit identifier.</param>
    /// <param name="dto">Check-in payload specifying toggle/amount/status/date.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>The updated habit DTO.</returns>
    Task<HabitDto> CheckInAsync(Guid userId, Guid habitId, HabitCheckInDto dto, CancellationToken cancellationToken = default);

    /// <summary>
    /// Computes annual consistency statistics and 12-week trends for a habit.
    /// </summary>
    /// <param name="userId">The owner's user identifier.</param>
    /// <param name="habitId">The habit identifier.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>Habit statistics DTO.</returns>
    Task<HabitStatsDto> GetHabitStatsAsync(Guid userId, Guid habitId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves daily habit history cells over a bounded day range.
    /// </summary>
    /// <param name="userId">The owner's user identifier.</param>
    /// <param name="habitId">The habit identifier.</param>
    /// <param name="days">Number of trailing days to return (1–366).</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    /// <returns>List of daily habit status cells.</returns>
    Task<List<HabitDayCellDto>> GetHabitHistoryAsync(Guid userId, Guid habitId, int days = 90, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates the display order indices of the user's habits.
    /// </summary>
    /// <param name="userId">The owner's user identifier.</param>
    /// <param name="dto">Ordered list of habit identifiers.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task ReorderHabitsAsync(Guid userId, ReorderHabitsDto dto, CancellationToken cancellationToken = default);

    /// <summary>
    /// Advances habits configured with an automatic completion trigger from another module.
    /// </summary>
    /// <param name="userId">The owner's user identifier.</param>
    /// <param name="source">Auto-completion source name (e.g., WaterLog, WorkoutSession).</param>
    /// <param name="value">Incremental progress value contributed by the event.</param>
    /// <param name="cancellationToken">A token to monitor for cancellation requests.</param>
    Task HandleAutoCompleteTriggerAsync(Guid userId, string source, double value = 1.0, CancellationToken cancellationToken = default);
}
