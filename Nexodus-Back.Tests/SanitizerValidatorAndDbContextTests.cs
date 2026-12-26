using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nexodus_Back.Application.DTOs;
using Nexodus_Back.Application.DTOs.Auth;
using Nexodus_Back.Application.DTOs.Diet;
using Nexodus_Back.Application.Validators;
using Nexodus_Back.Core.Entities;
using Nexodus_Back.Infrastructure.Data;
using Nexodus_Back.Infrastructure.Serialization;

namespace Nexodus_Back.Tests;

[Trait("Category", "SanitizerValidatorsAndDbContext")]
public class SanitizerValidatorAndDbContextTests
{
    [Fact]
    public void AiJsonSanitizer_PreservesUnitsInsideStringsWhileCleaningNumericSuffixes()
    {
        // Arrange
        const string messyJson = """
            ```json
            {
              "name": "Pasta Proteica",
              "notes": "Ratio 1:20g, cocinar a 180C}",
              "calories": 450kcal,
              "carbs": 0.0IsOptional: false,
              "estimatedGrams": 250g
            }
            ```
            """;

        // Act
        var extracted = AiJsonSanitizer.ExtractJson(messyJson);
        var sanitized = AiJsonSanitizer.Sanitize(extracted);
        using var doc = JsonDocument.Parse(sanitized);

        // Assert
        Assert.Equal("Ratio 1:20g, cocinar a 180C}", doc.RootElement.GetProperty("notes").GetString());
        Assert.Equal(450, doc.RootElement.GetProperty("calories").GetDouble());
        Assert.Equal(0.0, doc.RootElement.GetProperty("carbs").GetDouble());
        Assert.False(doc.RootElement.GetProperty("IsOptional").GetBoolean());
        Assert.Equal(250, doc.RootElement.GetProperty("estimatedGrams").GetDouble());
    }

    [Fact]
    public void SaveCardioSessionDtoValidator_RejectsInvalidDurationAndEnvironment()
    {
        var validator = new SaveCardioSessionDtoValidator();
        var now = DateTimeOffset.UtcNow;

        var invalid = new SaveCardioSessionDto(
            Name: "Run",
            Environment: "Space",
            ActivityType: "Running",
            TrackingMode: "GPS",
            StartTime: now,
            EndTime: now.AddMinutes(-5),
            TotalDurationSeconds: 0,
            DistanceKm: null,
            EstimatedCalories: null,
            IsAiGenerated: false,
            Notes: null,
            Segments: []);

        var result = validator.Validate(invalid);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(SaveCardioSessionDto.Environment));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(SaveCardioSessionDto.TotalDurationSeconds));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(SaveCardioSessionDto.EndTime));
    }

    [Fact]
    public void GenerateAiCardioRequestDtoValidator_InvalidPayload_RejectsEnvironmentModalityAndDuration()
    {
        // Arrange
        var cardioValidator = new GenerateAiCardioRequestDtoValidator();

        // Act
        var result = cardioValidator.Validate(new GenerateAiCardioRequestDto(
            Environment: "InvalidEnv",
            Modality: "Swimming",
            DurationMinutes: 500));

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(GenerateAiCardioRequestDto.Environment));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(GenerateAiCardioRequestDto.Modality));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(GenerateAiCardioRequestDto.DurationMinutes));
    }

    [Fact]
    public void SwapAiExerciseRequestDtoValidator_InvalidPayload_RejectsEmptyIdReasonAndRoutineType()
    {
        // Arrange
        var swapValidator = new SwapAiExerciseRequestDtoValidator();

        // Act
        var result = swapValidator.Validate(new SwapAiExerciseRequestDto(
            ExerciseIdToReplace: Guid.Empty,
            CurrentRoutineExerciseIds: [],
            RoutineType: "Yoga",
            Reason: "InvalidReason"));

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(SwapAiExerciseRequestDto.ExerciseIdToReplace));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(SwapAiExerciseRequestDto.RoutineType));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(SwapAiExerciseRequestDto.Reason));
    }

    [Fact]
    public void AiJsonSanitizer_FlexibleNumericConverters_ParseUnitSuffixedAndNullValues()
    {
        // Arrange
        const string json = """{"weight":"15.5g","calories":null,"reps":"12 reps"}""";

        // Act
        var parsed = AiJsonSanitizer.Deserialize<FlexibleNumericSample>(json);

        // Assert
        Assert.Equal(15.5, parsed.Weight);
        Assert.Equal(0.0, parsed.Calories);
        Assert.Equal(12, parsed.Reps);
    }

    private sealed class FlexibleNumericSample
    {
        public double Weight { get; set; }
        public double Calories { get; set; }
        public int Reps { get; set; }
    }

    [Fact]
    public void BulkCreatePantryItemsValidator_RejectsEmptyAndOversizedBatches()
    {
        var validator = new BulkCreatePantryItemsValidator();

        Assert.False(validator.Validate([]).IsValid);

        var oversized = Enumerable.Range(0, 101)
            .Select(i => new CreatePantryItemDto { Name = $"Item {i}", Quantity = 10, Unit = "g" })
            .ToList();
        Assert.False(validator.Validate(oversized).IsValid);
    }

    [Fact]
    public void RegisterRequestAndCreateRoutineValidators_RejectWeakPasswordAndDuplicateExercises()
    {
        var regValidator = new RegisterRequestValidator();
        var weakReg = regValidator.Validate(new RegisterRequest
        {
            Username = "patron",
            Email = "patron@nexodus.app",
            Password = "123"
        });
        Assert.False(weakReg.IsValid);

        var routineValidator = new CreateRoutineDtoValidator();
        var dupId = Guid.NewGuid();
        var dupRoutine = routineValidator.Validate(new CreateRoutineDto(
            Name: "Leg Day",
            Description: null,
            DifficultyLevel: "Intermedio",
            TargetDay: 3,
            Exercises:
            [
                new CreateRoutineExerciseDto(dupId, 4, 10, 90, 80),
                new CreateRoutineExerciseDto(dupId, 3, 12, 60, 60)
            ]));
        Assert.False(dupRoutine.IsValid);
    }

    [Fact]
    public void NexodusDbContext_ConfiguresUtcValueConvertersAndPerformanceIndexes()
    {
        // Arrange
        var options = new DbContextOptionsBuilder<NexodusDbContext>()
            .UseNpgsql("Host=localhost;Database=nexodus_test;Username=u;Password=p")
            .Options;

        using var db = new NexodusDbContext(options);

        // Act
        var userEntity = db.Model.FindEntityType(typeof(User))!;
        var pantryEntity = db.Model.FindEntityType(typeof(PantryItem))!;
        var refreshTokenEntity = db.Model.FindEntityType(typeof(RefreshToken))!;
        var routineEntity = db.Model.FindEntityType(typeof(Routine))!;
        var noteEntity = db.Model.FindEntityType(typeof(Note))!;

        var createdAtConverter = userEntity.FindProperty(nameof(User.CreatedAt))!.GetValueConverter();
        var expirationConverter = pantryEntity.FindProperty(nameof(PantryItem.ExpirationDate))!.GetValueConverter();

        // Assert
        Assert.NotNull(createdAtConverter);
        Assert.NotNull(expirationConverter);

        var unspecified = new DateTime(2026, 12, 17, 10, 0, 0, DateTimeKind.Unspecified);
        var convertedNonNull = (DateTime)createdAtConverter!.ConvertToProvider(unspecified)!;
        var convertedNullable = (DateTime)expirationConverter!.ConvertToProvider(unspecified)!;

        Assert.Equal(DateTimeKind.Utc, convertedNonNull.Kind);
        Assert.Equal(DateTimeKind.Utc, convertedNullable.Kind);

        Assert.Contains(refreshTokenEntity.GetIndexes(), ix => ix.Properties.Any(p => p.Name == nameof(RefreshToken.Token)));
        Assert.Contains(routineEntity.GetIndexes(), ix => ix.Properties.Any(p => p.Name == nameof(Routine.UserId)));
        Assert.Contains(noteEntity.GetIndexes(), ix => ix.Properties.Any(p => p.Name == nameof(Note.UserId)));
    }
}
