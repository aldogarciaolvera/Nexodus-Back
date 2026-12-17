using Moq;
using Nexodus_Back.Application.DTOs;
using Nexodus_Back.Application.DTOs.Habit;
using Nexodus_Back.Application.Interfaces;
using Nexodus_Back.Application.Services;
using Nexodus_Back.Core.Entities;
using Nexodus_Back.Core.Exceptions;
using Nexodus_Back.Core.Interfaces;

namespace Nexodus_Back.Tests;

[Trait("Category", "CardioHabitTodoRoutine")]
public class CardioHabitTodoAndRoutineTests
{
    [Fact]
    public async Task SaveSessionAsync_FiltersNonPositiveSegmentsAndHandlesNullState()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var cardioRepo = new Mock<ICardioRepository>();
        var userRepo = new Mock<IUserRepository>();

        userRepo.Setup(u => u.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = userId, Weight = 75 });

        CardioSession? saved = null;
        cardioRepo.Setup(c => c.AddAsync(It.IsAny<CardioSession>(), It.IsAny<CancellationToken>()))
            .Callback<CardioSession, CancellationToken>((s, _) => saved = s)
            .ReturnsAsync((CardioSession s, CancellationToken _) => s);

        var service = new CardioService(cardioRepo.Object, userRepo.Object);
        var start = DateTimeOffset.UtcNow.AddMinutes(-20);

        // Act
        var dto = await service.SaveSessionAsync(userId, new SaveCardioSessionDto(
            Name: "Intervals",
            Environment: "Outdoor",
            ActivityType: "Mixed",
            TrackingMode: "GPS",
            StartTime: start,
            EndTime: start.AddMinutes(10),
            TotalDurationSeconds: 600,
            DistanceKm: 2.0,
            EstimatedCalories: null,
            IsAiGenerated: false,
            Notes: null,
            Segments:
            [
                new CardioSegmentDto(1, "Jogging", -300, start, start.AddSeconds(1)),
                new CardioSegmentDto(2, null!, 0, start, start),
                new CardioSegmentDto(3, null!, 600, start, start.AddMinutes(10))
            ]));

        // Assert
        Assert.NotNull(saved);
        Assert.Single(saved!.Segments);
        Assert.Equal("Jogging", saved.Segments.Single().State);
        Assert.True(dto.EstimatedCalories > 0);
    }

    [Fact]
    public async Task GetUserSessionsAsync_ClampsExcessiveLimitToHundred()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var cardioRepo = new Mock<ICardioRepository>();
        cardioRepo.Setup(c => c.GetByUserIdAsync(userId, 100, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        var service = new CardioService(cardioRepo.Object, Mock.Of<IUserRepository>());

        // Act
        await service.GetUserSessionsAsync(userId, 5000);

        // Assert
        cardioRepo.Verify(c => c.GetByUserIdAsync(userId, 100, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HabitCheckInAsync_CompletedStatusWithZeroAmount_DoesNotBypassTargetOrAwardXp()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var habitId = Guid.NewGuid();
        var habit = new Habit
        {
            Id = habitId,
            UserId = userId,
            Name = "Drink Water",
            HabitType = "Build",
            TrackingType = "Numeric",
            TargetValue = 5.0,
            OnTapAction = "Exact",
            FrequencyType = "Daily"
        };

        var habitRepo = new Mock<IHabitRepository>();
        var gamification = new Mock<IGamificationService>();

        habitRepo.Setup(h => h.GetByIdAsync(userId, habitId, It.IsAny<CancellationToken>())).ReturnsAsync(habit);
        habitRepo.Setup(h => h.GetCompletionByDateAsync(habitId, "2026-12-17", It.IsAny<CancellationToken>()))
            .ReturnsAsync((HabitCompletion?)null);
        habitRepo.Setup(h => h.GetAllCompletionsAsync(habitId, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        habitRepo.Setup(h => h.GetCompletionsRangeAsync(habitId, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var service = new HabitService(habitRepo.Object, gamification.Object);

        // Act
        await service.CheckInAsync(userId, habitId, new HabitCheckInDto
        {
            Date = "2026-12-17",
            Amount = 0,
            Status = "Completed",
            Note = "Attempted XP bypass",
            Toggle = false
        });

        // Assert
        habitRepo.Verify(
            h => h.AddOrUpdateCompletionAsync(
                It.Is<HabitCompletion>(c => c.Status == "Missed"),
                It.IsAny<CancellationToken>()),
            Times.Once);
        gamification.Verify(
            g => g.RecordActivityAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task UpdateHabitAsync_ReplacesRemindersInsideTrackedCollection()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var habitId = Guid.NewGuid();
        var remindersList = new List<HabitReminder>
        {
            new() { Id = Guid.NewGuid(), HabitId = habitId, Time = "07:00", DaysOfWeek = "1,2,3", IsEnabled = true }
        };
        var habit = new Habit
        {
            Id = habitId,
            UserId = userId,
            Name = "Read",
            Reminders = remindersList
        };

        var habitRepo = new Mock<IHabitRepository>();
        habitRepo.Setup(h => h.GetByIdAsync(userId, habitId, It.IsAny<CancellationToken>())).ReturnsAsync(habit);
        habitRepo.Setup(h => h.UpdateAsync(habit, It.IsAny<CancellationToken>())).ReturnsAsync(habit);
        habitRepo.Setup(h => h.GetAllCompletionsAsync(habitId, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        habitRepo.Setup(h => h.GetCompletionsRangeAsync(habitId, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var service = new HabitService(habitRepo.Object, Mock.Of<IGamificationService>());

        // Act
        var dto = await service.UpdateHabitAsync(userId, habitId, new UpdateHabitDto
        {
            Name = "Read Books",
            Reminders = [new CreateHabitReminderDto { Time = "21:30", DaysOfWeek = "1,2,3,4,5", IsEnabled = true }]
        });

        // Assert
        Assert.Same(remindersList, habit.Reminders);
        Assert.Single(dto.Reminders);
        Assert.Equal("21:30", dto.Reminders[0].Time);
    }

    [Fact]
    public async Task GetHabitsAsync_ClampsRecentDaysAndBatchesUserCompletions()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var habitRepo = new Mock<IHabitRepository>();
        habitRepo.Setup(h => h.GetAllByUserIdAsync(userId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new Habit { Id = Guid.NewGuid(), UserId = userId, Name = "H1" },
                new Habit { Id = Guid.NewGuid(), UserId = userId, Name = "H2" }
            ]);
        habitRepo.Setup(h => h.GetCompletionsRangeForUserAsync(userId, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var service = new HabitService(habitRepo.Object, Mock.Of<IGamificationService>());

        // Act
        var results = (await service.GetHabitsAsync(userId, includeArchived: false, recentDays: 9999)).ToList();

        // Assert
        Assert.Equal(2, results.Count);
        Assert.Equal(365, results[0].RecentHistory.Count);
        habitRepo.Verify(h => h.GetCompletionsRangeForUserAsync(userId, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        habitRepo.Verify(h => h.GetCompletionsRangeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task MarkAsCompletedAsync_DailyHabitMissedYesterday_ResetsCurrentStreakToOne()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var todoId = Guid.NewGuid();
        var todo = new TodoList
        {
            Id = todoId,
            UserId = userId,
            Task = "Daily Walk",
            IsHabit = true,
            Frequency = "Daily",
            CurrentStreak = 12,
            HighestStreak = 12,
            LastCompletedAt = DateTime.UtcNow.AddDays(-2)
        };

        var todoRepo = new Mock<ITodoListRepository>();
        todoRepo.Setup(r => r.GetByIdAsync(userId, todoId, It.IsAny<CancellationToken>())).ReturnsAsync(todo);
        todoRepo.Setup(r => r.UpdateAsync(todo, It.IsAny<CancellationToken>())).ReturnsAsync(todo);

        var service = new TodoListService(todoRepo.Object);

        // Act
        var result = await service.MarkAsCompletedAsync(userId, todoId);

        // Assert
        Assert.Equal(1, result.CurrentStreak);
        Assert.Equal(12, result.HighestStreak);
    }

    [Fact]
    public async Task CreateRoutineAsync_DuplicateExerciseIds_ThrowsValidationException()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var dupId = Guid.NewGuid();
        var service = new RoutineService(
            Mock.Of<IRoutineRepository>(),
            Mock.Of<IExerciseRepository>(),
            Mock.Of<IStorageService>());

        // Act & Assert
        await Assert.ThrowsAsync<ValidationException>(() =>
            service.CreateRoutineAsync(userId, new CreateRoutineDto(
                Name: "Push",
                Description: null,
                DifficultyLevel: "Intermedio",
                TargetDay: 1,
                Exercises:
                [
                    new CreateRoutineExerciseDto(dupId, 3, 10, 90, 50),
                    new CreateRoutineExerciseDto(dupId, 3, 12, 90, 50)
                ])));
    }
}
