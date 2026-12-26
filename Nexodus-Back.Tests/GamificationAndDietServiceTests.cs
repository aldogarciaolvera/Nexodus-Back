using Moq;
using Nexodus_Back.Application.DTOs.Diet;
using Nexodus_Back.Application.Interfaces;
using Nexodus_Back.Application.Services;
using Nexodus_Back.Core.Entities;
using Nexodus_Back.Core.Exceptions;
using Nexodus_Back.Core.Interfaces;

namespace Nexodus_Back.Tests;

[Trait("Category", "GamificationAndDiet")]
public class GamificationAndDietServiceTests
{
    private static DietService CreateDietService(
        Mock<IDietTargetRepository>? targetRepo = null,
        Mock<IMealRepository>? mealRepo = null,
        Mock<IFoodRepository>? foodRepo = null,
        Mock<IWaterLogRepository>? waterRepo = null,
        Mock<IFastingRepository>? fastingRepo = null,
        Mock<IUserRepository>? userRepo = null,
        Mock<IOpenFoodFactsService>? offService = null,
        Mock<IWorkoutSessionRepository>? sessionRepo = null,
        Mock<ICategoryRepository>? categoryRepo = null,
        Mock<IRoutineRepository>? routineRepo = null,
        Mock<IUserGamificationRepository>? gamificationRepo = null,
        Mock<IHabitService>? habitService = null,
        Mock<IFinanceRepository>? financeRepo = null)
    {
        return new DietService(
            (targetRepo ?? new Mock<IDietTargetRepository>()).Object,
            (mealRepo ?? new Mock<IMealRepository>()).Object,
            (foodRepo ?? new Mock<IFoodRepository>()).Object,
            (waterRepo ?? new Mock<IWaterLogRepository>()).Object,
            (fastingRepo ?? new Mock<IFastingRepository>()).Object,
            (userRepo ?? new Mock<IUserRepository>()).Object,
            (offService ?? new Mock<IOpenFoodFactsService>()).Object,
            (sessionRepo ?? new Mock<IWorkoutSessionRepository>()).Object,
            (categoryRepo ?? new Mock<ICategoryRepository>()).Object,
            (routineRepo ?? new Mock<IRoutineRepository>()).Object,
            (gamificationRepo ?? new Mock<IUserGamificationRepository>()).Object,
            (habitService ?? new Mock<IHabitService>()).Object,
            (financeRepo ?? new Mock<IFinanceRepository>()).Object);
    }

    [Fact]
    public async Task RecordActivityAsync_SevenDayMilestone_AwardsMilestoneCyphersOnlyOncePerDay()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var yesterday = DateTime.UtcNow.Date.AddDays(-1).AddHours(12);
        var state = new UserGamification
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CurrentStreak = 6,
            HighestStreak = 6,
            LastActiveDate = yesterday,
            Cyphers = 100,
            NxpTotal = 0,
            Tier = "Initiate"
        };

        var repo = new Mock<IUserGamificationRepository>();
        repo.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(state);
        repo.Setup(r => r.UpdateAsync(state, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var service = new GamificationService(repo.Object);

        // Act: 1st activity reaches 7-day milestone (+20 Cyphers); 2nd and 3rd today must not re-award +20.
        await service.RecordActivityAsync(userId, "Workout");
        var cyphersAfterFirst = state.Cyphers;
        await service.RecordActivityAsync(userId, "WaterLog");
        await service.RecordActivityAsync(userId, "HabitCheckIn");

        // Assert
        Assert.Equal(7, state.CurrentStreak);
        Assert.Equal(120, cyphersAfterFirst);
        Assert.Equal(120, state.Cyphers);
    }

    [Fact]
    public async Task GetStatusAsync_ExpiredGraceWithFreezes_ConsumesOneFreezeAndDoesNotDrainOnRepeatCalls()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var threeDaysAgo = DateTime.UtcNow.Date.AddDays(-3);
        var state = new UserGamification
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CurrentStreak = 10,
            HighestStreak = 10,
            LastActiveDate = threeDaysAgo,
            StreakGracePeriodExpiresAt = DateTime.UtcNow.AddHours(-12),
            ScheduledRestDays = "",
            StreakFreezesAvailable = 3
        };

        var repo = new Mock<IUserGamificationRepository>();
        repo.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(state);
        repo.Setup(r => r.UpdateAsync(state, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var service = new GamificationService(repo.Object);

        // Act
        await service.GetStatusAsync(userId);
        await service.GetStatusAsync(userId);
        await service.GetStatusAsync(userId);

        // Assert
        Assert.Equal(2, state.StreakFreezesAvailable);
        Assert.Equal(10, state.CurrentStreak);
        Assert.Equal(DateTime.UtcNow.Date.AddDays(-1), state.LastActiveDate?.Date);
    }

    [Fact]
    public async Task GetDailySummaryAsync_SundayScheduledRoutineAndExtremeCarbReduction_UsesIsoDayAndClampsCalories()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var targetRepo = new Mock<IDietTargetRepository>();
        var mealRepo = new Mock<IMealRepository>();
        var waterRepo = new Mock<IWaterLogRepository>();
        var sessionRepo = new Mock<IWorkoutSessionRepository>();
        var gamificationRepo = new Mock<IUserGamificationRepository>();
        var routineRepo = new Mock<IRoutineRepository>();

        targetRepo.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DietTarget
            {
                UserId = userId,
                TargetCalories = 200,
                CarbsGrams = 300,
                IsCalorieCyclingEnabled = true,
                WorkoutDayCarbMultiplier = 1.2,
                RestDayCarbMultiplier = 0.2 // Drops 240g carbs = 960 kcal (> 200 target)
            });
        mealRepo.Setup(r => r.GetByDateAsync(userId, It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        waterRepo.Setup(r => r.GetByDateAsync(userId, It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((WaterLog?)null);
        sessionRepo.Setup(r => r.GetAllByUserIdAsync(userId, 50, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        gamificationRepo.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserGamification { UserId = userId, ScheduledRestDays = "Saturday" }); // Sunday is NOT a rest day

        // Scheduled only on Monday (ISO 1), not Sunday (ISO 7) -> Sunday is Rest day
        routineRepo.Setup(r => r.GetAllByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new Routine { Id = Guid.NewGuid(), UserId = userId, TargetDay = 1, Name = "Monday Push" }]);

        var service = CreateDietService(
            targetRepo: targetRepo,
            mealRepo: mealRepo,
            waterRepo: waterRepo,
            sessionRepo: sessionRepo,
            gamificationRepo: gamificationRepo,
            routineRepo: routineRepo);

        // 2026-12-20 is a Sunday
        var sunday = await service.GetDailySummaryAsync(userId, "2026-12-20");

        // Now add a Sunday routine (ISO 7) -> Sunday becomes Workout day
        routineRepo.Setup(r => r.GetAllByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new Routine { Id = Guid.NewGuid(), UserId = userId, TargetDay = 7, Name = "Sunday Legs" }]);

        var sundayWithRoutine = await service.GetDailySummaryAsync(userId, "2026-12-20");

        // Assert
        Assert.False(sunday.IsWorkoutDay);
        Assert.Equal("Rest", sunday.DayType);
        Assert.Equal(0, sunday.TargetCaloriesAdjusted); // Clamped at >= 0
        Assert.True(sundayWithRoutine.IsWorkoutDay);
        Assert.Equal("Workout", sundayWithRoutine.DayType);
    }

    [Fact]
    public async Task SetWaterAsync_OnlyTriggersAutoCompleteForPositiveDelta()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var waterRepo = new Mock<IWaterLogRepository>();
        var targetRepo = new Mock<IDietTargetRepository>();
        var habitService = new Mock<IHabitService>();

        targetRepo.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DietTarget { UserId = userId, WaterTargetMl = 2500 });

        waterRepo.SetupSequence(w => w.GetByDateAsync(userId, "2026-12-17", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WaterLog { UserId = userId, Date = "2026-12-17", ConsumedMl = 500 })
            .ReturnsAsync(new WaterLog { UserId = userId, Date = "2026-12-17", ConsumedMl = 1200 });

        waterRepo.Setup(w => w.SetWaterAsync(userId, "2026-12-17", 1200, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WaterLog { UserId = userId, Date = "2026-12-17", ConsumedMl = 1200 });
        waterRepo.Setup(w => w.SetWaterAsync(userId, "2026-12-17", 800, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WaterLog { UserId = userId, Date = "2026-12-17", ConsumedMl = 800 });

        var service = CreateDietService(targetRepo: targetRepo, waterRepo: waterRepo, habitService: habitService);

        // Act
        await service.SetWaterAsync(userId, new SetWaterDto { Date = "2026-12-17", TotalMl = 1200 });
        await service.SetWaterAsync(userId, new SetWaterDto { Date = "2026-12-17", TotalMl = 800 });

        // Assert: +700ml triggers 0.7L; -400ml does not trigger at all.
        habitService.Verify(
            h => h.HandleAutoCompleteTriggerAsync(userId, "WaterLog", It.Is<double>(v => Math.Abs(v - 0.7) < 0.0001), It.IsAny<CancellationToken>()),
            Times.Once);
        habitService.Verify(
            h => h.HandleAutoCompleteTriggerAsync(userId, "WaterLog", It.Is<double>(v => Math.Abs(v - 0.7) >= 0.0001), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task UpdateFoodAsync_OtherUsersPrivateFood_ThrowsForbiddenException()
    {
        // Arrange
        var foodId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var attackerId = Guid.NewGuid();

        var foodRepo = new Mock<IFoodRepository>();
        foodRepo.Setup(f => f.GetByIdAsync(foodId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Food { Id = foodId, Name = "Private Whey", IsCustom = true, UserId = ownerId });

        var service = CreateDietService(foodRepo: foodRepo);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.UpdateFoodAsync(foodId, attackerId, new CreateFoodItemDto
            {
                Name = "Hacked",
                Calories = 100
            }));
    }

    [Fact]
    public async Task UpdateMealAsync_WhenItemsClearedWithoutExplicitMacros_ResetsMacrosToZero()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var mealId = Guid.NewGuid();
        var mealRepo = new Mock<IMealRepository>();

        var existingMeal = new Meal
        {
            Id = mealId,
            UserId = userId,
            Date = "2026-12-17",
            MealType = "Lunch",
            Name = "Meal",
            Calories = 800,
            Protein = 60,
            Carbs = 70,
            Fat = 25
        };

        mealRepo.Setup(m => m.GetByIdAsync(mealId, userId, It.IsAny<CancellationToken>())).ReturnsAsync(existingMeal);
        mealRepo.Setup(m => m.UpdateAsync(existingMeal, It.IsAny<IEnumerable<MealItem>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Meal m, IEnumerable<MealItem>? _, CancellationToken _) => m);

        var service = CreateDietService(mealRepo: mealRepo);

        // Act
        var updated = await service.UpdateMealAsync(mealId, userId, new UpdateMealDto { Items = [] });

        // Assert
        Assert.Equal(0, updated.Calories);
        Assert.Equal(0, updated.Protein);
        Assert.Equal(0, updated.Carbs);
        Assert.Equal(0, updated.Fat);
    }
}
