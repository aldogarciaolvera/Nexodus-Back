using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nexodus_Back.Application.DTOs.Category;
using Nexodus_Back.Application.DTOs.Diet;
using Nexodus_Back.Application.Interfaces;
using Nexodus_Back.Core.Entities;
using Nexodus_Back.Core.Exceptions;
using Nexodus_Back.Core.Interfaces;

namespace Nexodus_Back.Application.Services;

/// <summary>
/// Service providing business logic for the Diet module, including targets, meals, foods, water, and fasting.
/// </summary>
public class DietService(
    IDietTargetRepository dietTargetRepo,
    IMealRepository mealRepo,
    IFoodRepository foodRepo,
    IWaterLogRepository waterRepo,
    IFastingRepository fastingRepo,
    IUserRepository userRepo,
    IOpenFoodFactsService openFoodFactsService,
    IWorkoutSessionRepository sessionRepo,
    ICategoryRepository categoryRepo,
    IRoutineRepository routineRepo,
    IUserGamificationRepository gamificationRepo,
    IHabitService habitService,
    IFinanceRepository financeRepo) : IDietService
{
    private readonly IDietTargetRepository _dietTargetRepo = dietTargetRepo ?? throw new ArgumentNullException(nameof(dietTargetRepo));
    private readonly IMealRepository _mealRepo = mealRepo ?? throw new ArgumentNullException(nameof(mealRepo));
    private readonly IFoodRepository _foodRepo = foodRepo ?? throw new ArgumentNullException(nameof(foodRepo));
    private readonly IWaterLogRepository _waterRepo = waterRepo ?? throw new ArgumentNullException(nameof(waterRepo));
    private readonly IFastingRepository _fastingRepo = fastingRepo ?? throw new ArgumentNullException(nameof(fastingRepo));
    private readonly IUserRepository _userRepo = userRepo ?? throw new ArgumentNullException(nameof(userRepo));
    private readonly IOpenFoodFactsService _openFoodFactsService = openFoodFactsService ?? throw new ArgumentNullException(nameof(openFoodFactsService));
    private readonly IWorkoutSessionRepository _sessionRepo = sessionRepo ?? throw new ArgumentNullException(nameof(sessionRepo));
    private readonly ICategoryRepository _categoryRepo = categoryRepo ?? throw new ArgumentNullException(nameof(categoryRepo));
    private readonly IRoutineRepository _routineRepo = routineRepo ?? throw new ArgumentNullException(nameof(routineRepo));
    private readonly IUserGamificationRepository _gamificationRepo = gamificationRepo ?? throw new ArgumentNullException(nameof(gamificationRepo));
    private readonly IHabitService _habitService = habitService ?? throw new ArgumentNullException(nameof(habitService));
    private readonly IFinanceRepository _financeRepo = financeRepo ?? throw new ArgumentNullException(nameof(financeRepo));

    #region Targets & Calculations

    public async Task<DietTargetDto> GetTargetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var target = await _dietTargetRepo.GetByUserIdAsync(userId, cancellationToken);
        if (target == null)
        {
            return new DietTargetDto
            {
                TargetCalories = 2000,
                ProteinGrams = 150,
                CarbsGrams = 200,
                FatGrams = 65,
                WaterTargetMl = 2500,
                FastingProtocol = "16:8",
                EatingWindowStart = "12:00",
                EatingWindowEnd = "20:00",
                IsCalorieCyclingEnabled = true,
                WorkoutDayCarbMultiplier = 1.20,
                RestDayCarbMultiplier = 0.80
            };
        }

        return MapToTargetDto(target);
    }

    public async Task<DietTargetDto> UpdateTargetAsync(Guid userId, DietTargetDto dto, CancellationToken cancellationToken = default)
    {
        if (dto.FoodBudgetCategoryId.HasValue)
        {
            var budgetCat = await _categoryRepo.GetByIdAsync(dto.FoodBudgetCategoryId.Value, cancellationToken);
            if (budgetCat == null)
                throw new NotFoundException($"Categoría de presupuesto '{dto.FoodBudgetCategoryId.Value}' no encontrada.");
            if (budgetCat.UserId.HasValue && budgetCat.UserId != userId)
                throw new ForbiddenException("No tienes permiso para usar esta categoría de presupuesto.");
        }

        var entity = new DietTarget
        {
            UserId = userId,
            TargetCalories = dto.TargetCalories,
            ProteinGrams = dto.ProteinGrams,
            CarbsGrams = dto.CarbsGrams,
            FatGrams = dto.FatGrams,
            WaterTargetMl = dto.WaterTargetMl,
            FastingProtocol = dto.FastingProtocol ?? "None",
            EatingWindowStart = dto.EatingWindowStart ?? "12:00",
            EatingWindowEnd = dto.EatingWindowEnd ?? "20:00",
            IsCalorieCyclingEnabled = dto.IsCalorieCyclingEnabled,
            WorkoutDayCarbMultiplier = dto.WorkoutDayCarbMultiplier > 0 ? dto.WorkoutDayCarbMultiplier : 1.20,
            RestDayCarbMultiplier = dto.RestDayCarbMultiplier > 0 ? dto.RestDayCarbMultiplier : 0.80,
            FoodBudgetAmount = dto.FoodBudgetAmount,
            FoodBudgetPeriod = string.IsNullOrWhiteSpace(dto.FoodBudgetPeriod) ? "Weekly" : dto.FoodBudgetPeriod,
            FoodBudgetCategoryId = dto.FoodBudgetCategoryId,
            FoodBudgetCurrency = string.IsNullOrWhiteSpace(dto.FoodBudgetCurrency) ? "MXN" : dto.FoodBudgetCurrency
        };

        var saved = await _dietTargetRepo.UpsertAsync(entity, cancellationToken);

        // Marcar que el usuario ya cuenta con la información de su dieta configurada
        var user = await _userRepo.GetByIdAsync(userId, cancellationToken);
        if (user != null && !user.Dieta)
        {
            user.Dieta = true;
            user.UpdatedAt = DateTime.UtcNow;
            await _userRepo.UpdateAsync(user, cancellationToken);
        }

        return MapToTargetDto(saved);
    }

    public Task<CalculatedTargetResponseDto> CalculateTargetAsync(CalculateTargetRequestDto request, CancellationToken cancellationToken = default)
    {
        // Mifflin-St Jeor Formula
        double bmr;
        var isFemale = string.Equals(request.BiologicalSex, "Female", StringComparison.OrdinalIgnoreCase);

        if (isFemale)
        {
            bmr = (10 * request.Weight) + (6.25 * request.Height) - (5 * request.Age) - 161;
        }
        else
        {
            bmr = (10 * request.Weight) + (6.25 * request.Height) - (5 * request.Age) + 5;
        }

        var activity = request.ActivityLevel?.Trim().ToLowerInvariant() ?? "moderate";
        double activityMultiplier = activity switch
        {
            "sedentary" or "sedentario" => 1.2,
            "light" or "ligero" => 1.375,
            "active" or "activo" => 1.725,
            "veryactive" or "very_active" or "muy_activo" or "muy activo" => 1.9,
            _ => 1.55 // "moderate" or "moderado"
        };

        double tdee = bmr * activityMultiplier;

        var goal = request.Goal?.Trim().ToLowerInvariant() ?? "maintenance";
        double targetCalories = goal switch
        {
            "cut" or "deficit" or "perder" or "definicion" or "definición" => Math.Max(1200, tdee - 450),
            "bulk" or "surplus" or "ganar" or "volumen" => tdee + 350,
            _ => tdee // "maintenance" or "mantenimiento"
        };

        // Macronutrient Breakdown
        // Protein: ~2.0g per kg of bodyweight
        double proteinGrams = Math.Round(request.Weight * 2.0);
        double proteinCalories = proteinGrams * 4;

        // Fat: ~25% of total calories (9 kcal/g)
        double fatGrams = Math.Round((targetCalories * 0.25) / 9);
        double fatCalories = fatGrams * 9;

        // Carbs: Remaining calories (4 kcal/g)
        double carbsCalories = Math.Max(0, targetCalories - proteinCalories - fatCalories);
        double carbsGrams = Math.Round(carbsCalories / 4);

        // Water: ~35 ml per kg
        double waterTargetMl = Math.Round(request.Weight * 35);

        var result = new CalculatedTargetResponseDto
        {
            Bmr = Math.Round(bmr, 0),
            Tdee = Math.Round(tdee, 0),
            TargetCalories = Math.Round(targetCalories, 0),
            ProteinGrams = proteinGrams,
            CarbsGrams = carbsGrams,
            FatGrams = fatGrams,
            WaterTargetMl = Math.Max(2000, waterTargetMl),
            FastingProtocol = "16:8",
            EatingWindowStart = "12:00",
            EatingWindowEnd = "20:00"
        };

        return Task.FromResult(result);
    }

    #endregion

    #region Meals & Daily Summary

    public async Task<DailyDietSummaryDto> GetDailySummaryAsync(Guid userId, string date, CancellationToken cancellationToken = default)
    {
        var meals = await _mealRepo.GetByDateAsync(userId, date, cancellationToken);
        var targetDto = await GetTargetAsync(userId, cancellationToken);
        var waterLog = await _waterRepo.GetByDateAsync(userId, date, cancellationToken);

        var mealDtos = meals.Select(MapToMealDto).ToList();

        var totalCalories = mealDtos.Sum(m => m.Calories);
        var totalProtein = mealDtos.Sum(m => m.Protein);
        var totalCarbs = mealDtos.Sum(m => m.Carbs);
        var totalFat = mealDtos.Sum(m => m.Fat);

        var mealsByType = new Dictionary<string, List<MealDto>>
        {
            ["Breakfast"] = mealDtos.Where(m => m.MealType.Equals("Breakfast", StringComparison.OrdinalIgnoreCase)).ToList(),
            ["Lunch"] = mealDtos.Where(m => m.MealType.Equals("Lunch", StringComparison.OrdinalIgnoreCase)).ToList(),
            ["Snack"] = mealDtos.Where(m => m.MealType.Equals("Snack", StringComparison.OrdinalIgnoreCase)).ToList(),
            ["Dinner"] = mealDtos.Where(m => m.MealType.Equals("Dinner", StringComparison.OrdinalIgnoreCase)).ToList()
        };

        // Net Caloric Balance & Workout Day detection
        double burnedCalories = 0;
        bool hasLoggedWorkout = false;
        try
        {
            var sessions = await _sessionRepo.GetAllByUserIdAsync(userId, 50, cancellationToken);
            var completedToday = sessions
                .Where(ws => ws.StartTime.ToString("yyyy-MM-dd") == date)
                .ToList();

            hasLoggedWorkout = completedToday.Count > 0;

            foreach (var session in completedToday.Where(ws => !ws.IsActive))
            {
                // Estimation: ~5 kcal per min + 0.02 kcal per kg of volume
                var durationMins = session.DurationSeconds / 60.0;
                var sessionBurned = (durationMins * 5.0) + (session.TotalVolumeKg * 0.02);
                burnedCalories += Math.Max(50.0, sessionBurned);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // Graceful fallback if session queries fail
        }

        // Determine if today is a Workout Day vs Rest Day
        bool isWorkoutDay = hasLoggedWorkout;
        if (!isWorkoutDay && DateTime.TryParse(date, out var parsedDate))
        {
            var dayName = parsedDate.DayOfWeek.ToString();
            try
            {
                var gamification = await _gamificationRepo.GetByUserIdAsync(userId, cancellationToken);
                var restDays = gamification?.ScheduledRestDays ?? "Saturday,Sunday";
                var isRestDay = restDays.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .Any(d => d.Equals(dayName, StringComparison.OrdinalIgnoreCase));

                if (!isRestDay)
                {
                    // Check if there is a routine scheduled for this day (ISO 1=Mon .. 7=Sun)
                    var routines = await _routineRepo.GetAllByUserIdAsync(userId, cancellationToken);
                    var isoDay = parsedDate.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)parsedDate.DayOfWeek;
                    var hasScheduledDays = routines.Any(r => r.TargetDay.HasValue);
                    isWorkoutDay = hasScheduledDays
                        ? routines.Any(r => r.TargetDay == isoDay)
                        : !isRestDay;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                // If gamification/routine check fails, fallback to weekday = workout, weekend = rest
                isWorkoutDay = parsedDate.DayOfWeek != DayOfWeek.Saturday && parsedDate.DayOfWeek != DayOfWeek.Sunday;
            }
        }

        // Apply Calorie / Carb Cycling (Option A: +20% carbs on gym days, -20% on rest days)
        double targetCarbsAdjusted = targetDto.CarbsGrams;
        double targetCaloriesAdjusted = targetDto.TargetCalories;
        string dayType = isWorkoutDay ? "Workout" : "Rest";

        if (targetDto.IsCalorieCyclingEnabled)
        {
            if (isWorkoutDay)
            {
                var multiplier = targetDto.WorkoutDayCarbMultiplier > 0 ? targetDto.WorkoutDayCarbMultiplier : 1.20;
                targetCarbsAdjusted = Math.Round(targetDto.CarbsGrams * multiplier, 1);
                var extraCarbs = targetCarbsAdjusted - targetDto.CarbsGrams;
                targetCaloriesAdjusted = Math.Round(targetDto.TargetCalories + (extraCarbs * 4.0), 1);
            }
            else
            {
                var multiplier = targetDto.RestDayCarbMultiplier > 0 ? targetDto.RestDayCarbMultiplier : 0.80;
                targetCarbsAdjusted = Math.Round(targetDto.CarbsGrams * multiplier, 1);
                var reducedCarbs = targetDto.CarbsGrams - targetCarbsAdjusted;
                targetCaloriesAdjusted = Math.Max(0, Math.Round(targetDto.TargetCalories - (reducedCarbs * 4.0), 1));
            }
        }

        var netCalories = totalCalories - burnedCalories;

        return new DailyDietSummaryDto
        {
            Date = date,
            ConsumedCalories = Math.Round(totalCalories, 1),
            ConsumedProtein = Math.Round(totalProtein, 1),
            ConsumedCarbs = Math.Round(totalCarbs, 1),
            ConsumedFat = Math.Round(totalFat, 1),
            ConsumedWaterMl = waterLog?.ConsumedMl ?? 0,
            BurnedCalories = Math.Round(burnedCalories, 1),
            NetCalories = Math.Round(netCalories, 1),
            IsWorkoutDay = isWorkoutDay,
            DayType = dayType,
            TargetCarbsAdjusted = targetCarbsAdjusted,
            TargetCaloriesAdjusted = targetCaloriesAdjusted,
            Target = targetDto,
            MealsByType = mealsByType,
            Meals = mealDtos
        };
    }

    public async Task<MealDto> CreateMealAsync(Guid userId, CreateMealDto dto, CancellationToken cancellationToken = default)
    {
        await ValidateMealFoodAccessAsync(userId, dto.Items.Select(i => i.FoodId), cancellationToken);

        var mealId = Guid.NewGuid();
        var items = dto.Items.Select(i => new MealItem
        {
            Id = Guid.NewGuid(),
            MealId = mealId,
            FoodId = i.FoodId,
            FoodName = i.FoodName,
            Quantity = i.Quantity,
            Unit = i.Unit,
            Calories = i.Calories,
            Protein = i.Protein,
            Carbs = i.Carbs,
            Fat = i.Fat
        }).ToList();

        var hasItems = items.Count > 0;
        var meal = new Meal
        {
            Id = mealId,
            UserId = userId,
            Date = dto.Date,
            MealType = dto.MealType,
            Name = dto.Name,
            Time = dto.Time,
            IsCompleted = dto.IsCompleted,
            Calories = hasItems ? items.Sum(i => i.Calories) : dto.Calories,
            Protein = hasItems ? items.Sum(i => i.Protein) : dto.Protein,
            Carbs = hasItems ? items.Sum(i => i.Carbs) : dto.Carbs,
            Fat = hasItems ? items.Sum(i => i.Fat) : dto.Fat,
            Items = items
        };

        var created = await _mealRepo.CreateAsync(meal, cancellationToken);
        return MapToMealDto(created);
    }

    public async Task<MealDto> UpdateMealAsync(Guid id, Guid userId, UpdateMealDto dto, CancellationToken cancellationToken = default)
    {
        var meal = await _mealRepo.GetByIdAsync(id, userId, cancellationToken);
        if (meal == null)
            throw new NotFoundException($"Comida con ID '{id}' no encontrada.");

        if (!string.IsNullOrWhiteSpace(dto.MealType)) meal.MealType = dto.MealType;
        if (!string.IsNullOrWhiteSpace(dto.Name)) meal.Name = dto.Name;
        if (!string.IsNullOrWhiteSpace(dto.Time)) meal.Time = dto.Time;
        if (dto.IsCompleted.HasValue) meal.IsCompleted = dto.IsCompleted.Value;

        List<MealItem>? newItems = null;

        if (dto.Items != null)
        {
            await ValidateMealFoodAccessAsync(userId, dto.Items.Select(i => i.FoodId), cancellationToken);

            newItems = dto.Items.Select(item => new MealItem
            {
                Id = Guid.NewGuid(),
                MealId = meal.Id,
                FoodId = item.FoodId,
                FoodName = item.FoodName,
                Quantity = item.Quantity,
                Unit = item.Unit,
                Calories = item.Calories,
                Protein = item.Protein,
                Carbs = item.Carbs,
                Fat = item.Fat
            }).ToList();

            if (newItems.Count > 0)
            {
                meal.Calories = newItems.Sum(i => i.Calories);
                meal.Protein = newItems.Sum(i => i.Protein);
                meal.Carbs = newItems.Sum(i => i.Carbs);
                meal.Fat = newItems.Sum(i => i.Fat);
            }
            else
            {
                meal.Calories = dto.Calories ?? 0;
                meal.Protein = dto.Protein ?? 0;
                meal.Carbs = dto.Carbs ?? 0;
                meal.Fat = dto.Fat ?? 0;
            }
        }
        else
        {
            if (dto.Calories.HasValue) meal.Calories = dto.Calories.Value;
            if (dto.Protein.HasValue) meal.Protein = dto.Protein.Value;
            if (dto.Carbs.HasValue) meal.Carbs = dto.Carbs.Value;
            if (dto.Fat.HasValue) meal.Fat = dto.Fat.Value;
        }

        var updated = await _mealRepo.UpdateAsync(meal, newItems, cancellationToken);
        return MapToMealDto(updated);
    }

    public async Task DeleteMealAsync(Guid id, Guid userId, CancellationToken cancellationToken = default)
    {
        var meal = await _mealRepo.GetByIdAsync(id, userId, cancellationToken);
        if (meal == null)
            throw new NotFoundException($"Comida con ID '{id}' no encontrada.");

        await _mealRepo.DeleteAsync(meal, cancellationToken);
    }

    #endregion

    #region Foods

    public async Task<List<CategoryDto>> GetFoodCategoriesAsync(CancellationToken cancellationToken = default)
    {
        var categories = await _categoryRepo.GetByTypeAsync("Food", cancellationToken);
        return categories.Select(c => new CategoryDto
        {
            Id = c.Id,
            UserId = c.UserId,
            Name = c.Name,
            Description = c.Description,
            MonthlyLimit = c.MonthlyLimit,
            Type = c.Type,
            CreatedAt = c.CreatedAt
        }).ToList();
    }

    public async Task<FoodSearchResponseDto> SearchFoodsAsync(string query, Guid userId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var safePage = page > 0 ? page : 1;
        var safePageSize = pageSize is > 0 and <= 100 ? pageSize : 20;

        var (items, totalCount) = await _foodRepo.SearchAsync(query, userId, safePage, safePageSize, cancellationToken);

        return new FoodSearchResponseDto
        {
            Items = items.Select(MapToFoodDto).ToList(),
            TotalCount = totalCount,
            Page = safePage,
            PageSize = safePageSize
        };
    }

    public async Task<FoodItemDto> GetFoodByBarcodeAsync(string barcode, Guid? userId = null, CancellationToken cancellationToken = default)
    {
        var food = await _foodRepo.GetByBarcodeAsync(barcode, userId, cancellationToken);
        if (food == null)
        {
            // Fallback: Query global Open Food Facts API
            var externalFood = await _openFoodFactsService.LookupBarcodeAsync(barcode, cancellationToken);
            if (externalFood != null)
            {
                // Cache into local database for future instant lookups (as public shared food)
                externalFood.IsCustom = false;
                externalFood.UserId = null;
                food = await _foodRepo.CreateOrGetPublicByBarcodeAsync(externalFood, cancellationToken);
            }
        }

        if (food == null)
            throw new NotFoundException($"Alimento con código de barras '{barcode}' no encontrado en el catálogo local ni en Open Food Facts.");

        return MapToFoodDto(food);
    }

    public async Task<FoodItemDto> CreateCustomFoodAsync(Guid userId, CreateFoodItemDto dto, CancellationToken cancellationToken = default)
    {
        dto.Category = await ValidateAndResolveFoodCategoryNameAsync(userId, dto.CategoryId, dto.Category, cancellationToken);

        // 1. Si el usuario ya cuenta con un alimento personalizado con el mismo código o nombre, actualizarlo para evitar duplicados
        var existingCustom = await _foodRepo.GetUserCustomFoodAsync(userId, dto.Barcode, dto.Name, cancellationToken);
        if (existingCustom != null)
        {
            existingCustom.Name = dto.Name;
            existingCustom.Brand = dto.Brand;
            existingCustom.Barcode = dto.Barcode ?? existingCustom.Barcode;
            existingCustom.CategoryId = dto.CategoryId ?? existingCustom.CategoryId;
            existingCustom.Category = dto.Category ?? existingCustom.Category;
            existingCustom.ServingSize = dto.ServingSize;
            existingCustom.ServingUnit = dto.ServingUnit;
            existingCustom.Calories = dto.Calories;
            existingCustom.Protein = dto.Protein;
            existingCustom.Carbs = dto.Carbs;
            existingCustom.Fat = dto.Fat;
            existingCustom.Fiber = dto.Fiber;
            existingCustom.SodiumMg = dto.SodiumMg;
            existingCustom.PotassiumMg = dto.PotassiumMg;

            var updated = await _foodRepo.UpdateAsync(existingCustom, cancellationToken);
            return MapToFoodDto(updated);
        }

        // 2. Si ya existe un alimento público en el catálogo general:
        // Como ya existe públicamente, este registro se almacena como copia personalizada del usuario para no sobreescribir el público
        var existingPublic = await _foodRepo.GetPublicFoodAsync(dto.Barcode, dto.Name, cancellationToken);
        if (existingPublic != null)
        {
            var userCustomFood = new Food
            {
                Name = dto.Name,
                Brand = dto.Brand ?? existingPublic.Brand,
                Barcode = dto.Barcode ?? existingPublic.Barcode,
                CategoryId = dto.CategoryId ?? existingPublic.CategoryId,
                Category = dto.Category ?? existingPublic.Category,
                ServingSize = dto.ServingSize,
                ServingUnit = dto.ServingUnit,
                Calories = dto.Calories,
                Protein = dto.Protein,
                Carbs = dto.Carbs,
                Fat = dto.Fat,
                Fiber = dto.Fiber,
                SodiumMg = dto.SodiumMg,
                PotassiumMg = dto.PotassiumMg,
                IsCustom = true,
                UserId = userId
            };

            var createdCustom = await _foodRepo.CreateAsync(userCustomFood, cancellationToken);
            return MapToFoodDto(createdCustom);
        }

        // 3. Es un alimento totalmente nuevo que no existía en el catálogo:
        // ¡Se crea públicamente (IsCustom = false, UserId = null) para que TODOS los usuarios puedan verlo y consumirlo!
        var newPublicFood = new Food
        {
            Name = dto.Name,
            Brand = dto.Brand,
            Barcode = dto.Barcode,
            CategoryId = dto.CategoryId,
            Category = dto.Category,
            ServingSize = dto.ServingSize,
            ServingUnit = dto.ServingUnit,
            Calories = dto.Calories,
            Protein = dto.Protein,
            Carbs = dto.Carbs,
            Fat = dto.Fat,
            Fiber = dto.Fiber,
            SodiumMg = dto.SodiumMg,
            PotassiumMg = dto.PotassiumMg,
            IsCustom = false, // Público para toda la comunidad
            UserId = null     // Sin asignar a un único usuario (catálogo global)
        };

        var created = await _foodRepo.CreateAsync(newPublicFood, cancellationToken);
        return MapToFoodDto(created);
    }

    public async Task<FoodItemDto> UpdateFoodAsync(Guid id, Guid userId, CreateFoodItemDto dto, CancellationToken cancellationToken = default)
    {
        var existing = await _foodRepo.GetByIdAsync(id, cancellationToken);
        if (existing == null)
            throw new NotFoundException($"Alimento con ID '{id}' no encontrado.");

        if (existing.IsCustom && existing.UserId != userId)
            throw new ForbiddenException("No tienes permiso para modificar este alimento personalizado.");

        dto.Category = await ValidateAndResolveFoodCategoryNameAsync(userId, dto.CategoryId, dto.Category, cancellationToken);

        // Si ya es un alimento personalizado del usuario autenticado, actualizarlo directamente
        if (existing.IsCustom && existing.UserId == userId)
        {
            existing.Name = dto.Name;
            existing.Brand = dto.Brand;
            existing.Barcode = dto.Barcode;
            existing.CategoryId = dto.CategoryId ?? existing.CategoryId;
            existing.Category = dto.Category ?? existing.Category;
            existing.ServingSize = dto.ServingSize;
            existing.ServingUnit = dto.ServingUnit;
            existing.Calories = dto.Calories;
            existing.Protein = dto.Protein;
            existing.Carbs = dto.Carbs;
            existing.Fat = dto.Fat;
            existing.Fiber = dto.Fiber;
            existing.SodiumMg = dto.SodiumMg;
            existing.PotassiumMg = dto.PotassiumMg;

            var updated = await _foodRepo.UpdateAsync(existing, cancellationToken);
            return MapToFoodDto(updated);
        }

        // Si es un alimento del sistema u otro, verificar si el usuario ya tenía una copia personalizada previa
        var userCustom = await _foodRepo.GetUserCustomFoodAsync(userId, existing.Barcode ?? dto.Barcode, existing.Name, cancellationToken);
        if (userCustom != null)
        {
            userCustom.Name = dto.Name;
            userCustom.Brand = dto.Brand;
            userCustom.Barcode = dto.Barcode ?? userCustom.Barcode;
            userCustom.CategoryId = dto.CategoryId ?? userCustom.CategoryId;
            userCustom.Category = dto.Category ?? userCustom.Category;
            userCustom.ServingSize = dto.ServingSize;
            userCustom.ServingUnit = dto.ServingUnit;
            userCustom.Calories = dto.Calories;
            userCustom.Protein = dto.Protein;
            userCustom.Carbs = dto.Carbs;
            userCustom.Fat = dto.Fat;
            userCustom.Fiber = dto.Fiber;
            userCustom.SodiumMg = dto.SodiumMg;
            userCustom.PotassiumMg = dto.PotassiumMg;

            var updated = await _foodRepo.UpdateAsync(userCustom, cancellationToken);
            return MapToFoodDto(updated);
        }

        // Si no existía copia personalizada previa, crear una copia personalizada asociada a este usuario
        var newCustom = new Food
        {
            Name = dto.Name,
            Brand = dto.Brand,
            Barcode = dto.Barcode ?? existing.Barcode,
            CategoryId = dto.CategoryId ?? existing.CategoryId,
            Category = dto.Category ?? existing.Category,
            ServingSize = dto.ServingSize,
            ServingUnit = dto.ServingUnit,
            Calories = dto.Calories,
            Protein = dto.Protein,
            Carbs = dto.Carbs,
            Fat = dto.Fat,
            Fiber = dto.Fiber,
            SodiumMg = dto.SodiumMg,
            PotassiumMg = dto.PotassiumMg,
            IsCustom = true,
            UserId = userId
        };

        var created = await _foodRepo.CreateAsync(newCustom, cancellationToken);
        return MapToFoodDto(created);
    }

    #endregion

    #region Water

    public async Task<WaterLogDto> GetWaterAsync(Guid userId, string date, CancellationToken cancellationToken = default)
    {
        var log = await _waterRepo.GetByDateAsync(userId, date, cancellationToken);
        var target = await GetTargetAsync(userId, cancellationToken);

        var consumed = log?.ConsumedMl ?? 0;
        var targetMl = target.WaterTargetMl > 0 ? target.WaterTargetMl : 2500;
        var percentage = Math.Round((consumed / targetMl) * 100, 1);

        return new WaterLogDto
        {
            Date = date,
            ConsumedMl = consumed,
            TargetMl = targetMl,
            Percentage = percentage
        };
    }

    public async Task<WaterLogDto> AddWaterAsync(Guid userId, AddWaterDto dto, CancellationToken cancellationToken = default)
    {
        var log = await _waterRepo.AddWaterAsync(userId, dto.Date, dto.AmountMl, cancellationToken);
        var target = await GetTargetAsync(userId, cancellationToken);

        var targetMl = target.WaterTargetMl > 0 ? target.WaterTargetMl : 2500;
        var percentage = Math.Round((log.ConsumedMl / targetMl) * 100, 1);

        try
        {
            await _habitService.HandleAutoCompleteTriggerAsync(userId, "WaterLog", dto.AmountMl / 1000.0, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // Fail-safe
        }

        return new WaterLogDto
        {
            Date = dto.Date,
            ConsumedMl = log.ConsumedMl,
            TargetMl = targetMl,
            Percentage = percentage
        };
    }

    public async Task<WaterLogDto> SetWaterAsync(Guid userId, SetWaterDto dto, CancellationToken cancellationToken = default)
    {
        var previousLog = await _waterRepo.GetByDateAsync(userId, dto.Date, cancellationToken);
        var previousMl = previousLog?.ConsumedMl ?? 0;

        var log = await _waterRepo.SetWaterAsync(userId, dto.Date, dto.TotalMl, cancellationToken);
        var target = await GetTargetAsync(userId, cancellationToken);

        var targetMl = target.WaterTargetMl > 0 ? target.WaterTargetMl : 2500;
        var percentage = Math.Round((log.ConsumedMl / targetMl) * 100, 1);

        var deltaMl = log.ConsumedMl - previousMl;
        if (deltaMl > 0)
        {
            try
            {
                await _habitService.HandleAutoCompleteTriggerAsync(userId, "WaterLog", deltaMl / 1000.0, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                // Fail-safe
            }
        }

        return new WaterLogDto
        {
            Date = dto.Date,
            ConsumedMl = log.ConsumedMl,
            TargetMl = targetMl,
            Percentage = percentage
        };
    }

    #endregion

    #region Fasting

    public async Task<FastingStatusDto> GetFastingStatusAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var active = await _fastingRepo.GetActiveFastingAsync(userId, cancellationToken);
        if (active == null)
        {
            return new FastingStatusDto
            {
                IsFasting = false,
                StartTime = null,
                EndTime = null,
                TargetHours = 16,
                ElapsedHours = 0,
                RemainingHours = 0,
                ProgressPercentage = 0,
                EstimatedEndTime = null,
                FastingProtocol = "16:8"
            };
        }

        var now = DateTime.UtcNow;
        var elapsed = (now - active.StartTime).TotalHours;
        var remaining = Math.Max(0, active.TargetHours - elapsed);
        var progress = active.TargetHours > 0 ? Math.Min(100, Math.Round((elapsed / active.TargetHours) * 100, 1)) : 0;
        var estimatedEnd = active.StartTime.AddHours(active.TargetHours);

        return new FastingStatusDto
        {
            IsFasting = true,
            StartTime = active.StartTime,
            EndTime = null,
            TargetHours = active.TargetHours,
            ElapsedHours = Math.Round(elapsed, 2),
            RemainingHours = Math.Round(remaining, 2),
            ProgressPercentage = progress,
            EstimatedEndTime = estimatedEnd,
            FastingProtocol = active.FastingProtocol
        };
    }

    public async Task<FastingStatusDto> StartFastingAsync(Guid userId, StartFastingDto dto, CancellationToken cancellationToken = default)
    {
        var targetHours = dto.TargetHours > 0 ? dto.TargetHours : 16;
        var protocol = string.IsNullOrWhiteSpace(dto.FastingProtocol) ? "16:8" : dto.FastingProtocol;
        var startTime = dto.StartTime.HasValue ? EnsureUtc(dto.StartTime.Value) : DateTime.UtcNow;

        var active = await _fastingRepo.StartFastingAsync(userId, targetHours, protocol, startTime, cancellationToken);

        var now = DateTime.UtcNow;
        var elapsed = (now - active.StartTime).TotalHours;
        var remaining = Math.Max(0, active.TargetHours - elapsed);
        var progress = active.TargetHours > 0 ? Math.Min(100, Math.Round((elapsed / active.TargetHours) * 100, 1)) : 0;
        var estimatedEnd = active.StartTime.AddHours(active.TargetHours);

        return new FastingStatusDto
        {
            IsFasting = true,
            StartTime = active.StartTime,
            EndTime = null,
            TargetHours = active.TargetHours,
            ElapsedHours = Math.Round(elapsed, 2),
            RemainingHours = Math.Round(remaining, 2),
            ProgressPercentage = progress,
            EstimatedEndTime = estimatedEnd,
            FastingProtocol = active.FastingProtocol
        };
    }

    public async Task<FastingStatusDto> StopFastingAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var stopped = await _fastingRepo.StopFastingAsync(userId, DateTime.UtcNow, cancellationToken);

        return new FastingStatusDto
        {
            IsFasting = false,
            StartTime = stopped.StartTime,
            EndTime = stopped.EndTime,
            TargetHours = stopped.TargetHours,
            ElapsedHours = stopped.EndTime.HasValue ? Math.Round((stopped.EndTime.Value - stopped.StartTime).TotalHours, 2) : 0,
            RemainingHours = 0,
            ProgressPercentage = 100,
            EstimatedEndTime = stopped.EndTime,
            FastingProtocol = stopped.FastingProtocol
        };
    }

    #endregion

    #region Mapping Helpers

    public async Task<FoodBudgetSummaryDto> GetFoodBudgetSummaryAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var target = await _dietTargetRepo.GetByUserIdAsync(userId, cancellationToken);
        var period = string.IsNullOrWhiteSpace(target?.FoodBudgetPeriod) ? "Weekly" : target.FoodBudgetPeriod;
        var currency = string.IsNullOrWhiteSpace(target?.FoodBudgetCurrency) ? "MXN" : target.FoodBudgetCurrency;

        var now = DateTime.UtcNow.Date;
        DateTime periodStart;
        DateTime periodEnd;

        if (string.Equals(period, "Monthly", StringComparison.OrdinalIgnoreCase))
        {
            periodStart = new DateTime(now.Year, now.Month, 1);
            periodEnd = periodStart.AddMonths(1).AddDays(-1);
        }
        else if (string.Equals(period, "Biweekly", StringComparison.OrdinalIgnoreCase))
        {
            if (now.Day <= 15)
            {
                periodStart = new DateTime(now.Year, now.Month, 1);
                periodEnd = new DateTime(now.Year, now.Month, 15);
            }
            else
            {
                periodStart = new DateTime(now.Year, now.Month, 16);
                periodEnd = new DateTime(now.Year, now.Month, 1).AddMonths(1).AddDays(-1);
            }
        }
        else // Weekly (Monday - Sunday)
        {
            var diff = (7 + (now.DayOfWeek - DayOfWeek.Monday)) % 7;
            periodStart = now.AddDays(-diff);
            periodEnd = periodStart.AddDays(6);
        }

        var userCategories = (await _categoryRepo.GetByUserIdAsync(userId, cancellationToken)).ToList();
        Category? linkedCategory = null;
        if (target?.FoodBudgetCategoryId is Guid catId)
        {
            linkedCategory = userCategories.FirstOrDefault(c => c.Id == catId);
        }

        // If user linked a Finance category with MonthlyLimit and didn't set FoodBudgetAmount explicitly, derive from it
        decimal? budgetAmount = target?.FoodBudgetAmount;
        if ((!budgetAmount.HasValue || budgetAmount <= 0) && linkedCategory?.MonthlyLimit is > 0)
        {
            budgetAmount = string.Equals(period, "Weekly", StringComparison.OrdinalIgnoreCase)
                ? Math.Round(linkedCategory.MonthlyLimit.Value / 4m, 2)
                : string.Equals(period, "Biweekly", StringComparison.OrdinalIgnoreCase)
                    ? Math.Round(linkedCategory.MonthlyLimit.Value / 2m, 2)
                    : linkedCategory.MonthlyLimit.Value;
        }

        var finances = await _financeRepo.GetAllByUserIdAsync(userId, cancellationToken);
        var foodCategoryIds = new HashSet<Guid>();
        if (linkedCategory != null)
        {
            foodCategoryIds.Add(linkedCategory.Id);
        }
        else
        {
            foreach (var c in userCategories)
            {
                var n = (c.Name ?? "").ToLowerInvariant();
                if (n.Contains("comida") || n.Contains("super") || n.Contains("súper") ||
                    n.Contains("alimento") || n.Contains("food") || n.Contains("despensa") ||
                    n.Contains("restaurante"))
                {
                    foodCategoryIds.Add(c.Id);
                }
            }
        }

        decimal spent = finances
            .Where(f =>
                (string.Equals(f.TransactionType, "Expense", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(f.TransactionType, "Gasto", StringComparison.OrdinalIgnoreCase)) &&
                f.TransactionDate.Date >= periodStart &&
                f.TransactionDate.Date <= periodEnd &&
                f.CategoryId.HasValue &&
                foodCategoryIds.Contains(f.CategoryId.Value))
            .Sum(f => f.Amount);

        decimal remaining = budgetAmount.HasValue ? Math.Max(0, budgetAmount.Value - spent) : 0;
        double percentage = budgetAmount is > 0 ? Math.Round((double)(spent / budgetAmount.Value) * 100, 1) : 0;

        int remainingDays = Math.Max(1, (periodEnd - now).Days + 1);
        decimal? suggestedPerMeal = budgetAmount is > 0
            ? Math.Round(remaining / (remainingDays * 3m), 2)
            : null;

        return new FoodBudgetSummaryDto
        {
            BudgetAmount = budgetAmount,
            Period = period,
            Currency = currency,
            SpentAmount = Math.Round(spent, 2),
            RemainingAmount = Math.Round(remaining, 2),
            PercentageUsed = percentage,
            SuggestedPerMealBudget = suggestedPerMeal,
            LinkedCategoryId = linkedCategory?.Id ?? target?.FoodBudgetCategoryId,
            LinkedCategoryName = linkedCategory?.Name,
            PeriodStartDate = periodStart.ToString("yyyy-MM-dd"),
            PeriodEndDate = periodEnd.ToString("yyyy-MM-dd")
        };
    }

    private static DietTargetDto MapToTargetDto(DietTarget entity) => new()
    {
        TargetCalories = entity.TargetCalories,
        ProteinGrams = entity.ProteinGrams,
        CarbsGrams = entity.CarbsGrams,
        FatGrams = entity.FatGrams,
        WaterTargetMl = entity.WaterTargetMl,
        FastingProtocol = entity.FastingProtocol,
        EatingWindowStart = entity.EatingWindowStart,
        EatingWindowEnd = entity.EatingWindowEnd,
        IsCalorieCyclingEnabled = entity.IsCalorieCyclingEnabled,
        WorkoutDayCarbMultiplier = entity.WorkoutDayCarbMultiplier,
        RestDayCarbMultiplier = entity.RestDayCarbMultiplier,
        FoodBudgetAmount = entity.FoodBudgetAmount,
        FoodBudgetPeriod = entity.FoodBudgetPeriod,
        FoodBudgetCategoryId = entity.FoodBudgetCategoryId,
        FoodBudgetCurrency = entity.FoodBudgetCurrency
    };

    private static MealDto MapToMealDto(Meal entity) => new()
    {
        Id = entity.Id,
        Date = entity.Date,
        MealType = entity.MealType,
        Name = entity.Name,
        Time = entity.Time,
        IsCompleted = entity.IsCompleted,
        Calories = entity.Calories,
        Protein = entity.Protein,
        Carbs = entity.Carbs,
        Fat = entity.Fat,
        Items = entity.Items.Select(i => new MealItemDto
        {
            Id = i.Id,
            FoodId = i.FoodId,
            FoodName = i.FoodName,
            Quantity = i.Quantity,
            Unit = i.Unit,
            Calories = i.Calories,
            Protein = i.Protein,
            Carbs = i.Carbs,
            Fat = i.Fat
        }).ToList()
    };

    private static FoodItemDto MapToFoodDto(Food entity) => new()
    {
        Id = entity.Id,
        Name = entity.Name,
        Brand = entity.Brand,
        Barcode = entity.Barcode,
        CategoryId = entity.CategoryId,
        Category = entity.Category,
        ServingSize = entity.ServingSize,
        ServingUnit = entity.ServingUnit,
        Calories = entity.Calories,
        Protein = entity.Protein,
        Carbs = entity.Carbs,
        Fat = entity.Fat,
        Fiber = entity.Fiber,
        SodiumMg = entity.SodiumMg,
        PotassiumMg = entity.PotassiumMg,
        IsCustom = entity.IsCustom
    };

    private async Task ValidateMealFoodAccessAsync(Guid userId, IEnumerable<Guid?> foodIds, CancellationToken cancellationToken)
    {
        var ids = foodIds.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
        if (ids.Count == 0)
            return;

        var foodsById = await _foodRepo.GetByIdsAsync(ids, cancellationToken);
        foreach (var foodId in ids)
        {
            if (!foodsById.TryGetValue(foodId, out var food))
                throw new NotFoundException($"Alimento con ID '{foodId}' no encontrado.");

            if (food.IsCustom && food.UserId.HasValue && food.UserId != userId)
                throw new ForbiddenException("No tienes permiso para usar un alimento privado de otro usuario.");
        }
    }

    private async Task<string?> ValidateAndResolveFoodCategoryNameAsync(
        Guid userId,
        Guid? categoryId,
        string? existingCategoryName,
        CancellationToken cancellationToken)
    {
        if (!categoryId.HasValue)
            return existingCategoryName;

        var cat = await _categoryRepo.GetByIdAsync(categoryId.Value, cancellationToken);
        if (cat == null)
            throw new NotFoundException($"Categoría con ID '{categoryId.Value}' no encontrada.");

        if (cat.UserId.HasValue && cat.UserId != userId)
            throw new ForbiddenException("No tienes permiso para usar esta categoría.");

        if (!string.Equals(cat.Type, "Food", StringComparison.OrdinalIgnoreCase))
            throw new ValidationException(new Dictionary<string, string[]>
            {
                { "CategoryId", new[] { "La categoría especificada no es de tipo 'Food'." } }
            });

        return string.IsNullOrWhiteSpace(existingCategoryName) ? cat.Name : existingCategoryName;
    }

    private static DateTime EnsureUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    #endregion
}
