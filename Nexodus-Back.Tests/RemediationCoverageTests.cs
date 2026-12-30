using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Nexodus_Back.API.Middleware;
using Nexodus_Back.Application.DTOs;
using Nexodus_Back.Application.DTOs.Category;
using Nexodus_Back.Application.DTOs.Diet;
using Nexodus_Back.Application.DTOs.Finance;
using Nexodus_Back.Application.Interfaces;
using Nexodus_Back.Application.Services;
using Nexodus_Back.Core.Entities;
using Nexodus_Back.Core.Enums;
using Nexodus_Back.Core.Exceptions;
using Nexodus_Back.Core.Interfaces;
using Nexodus_Back.Infrastructure.Configuration;
using Nexodus_Back.Infrastructure.Services;

namespace Nexodus_Back.Tests;

[Trait("Category", "Remediation")]
public class RemediationCoverageTests
{
    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return responder(request, cancellationToken);
        }
    }

    private static IHttpClientFactory CreateFactory(HttpMessageHandler handler)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient("GeminiVision"))
            .Returns(() => new HttpClient(handler, disposeHandler: false));
        return factory.Object;
    }

    [Fact]
    public async Task CategoryService_GetByIdUpdateAndDelete_OtherUser_ThrowsForbiddenException()
    {
        // Arrange
        var ownerId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();

        var repo = new Mock<ICategoryRepository>();
        repo.Setup(r => r.GetByIdAsync(categoryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Category { Id = categoryId, UserId = ownerId, Name = "Food" });

        var service = new CategoryService(repo.Object);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetByIdAsync(otherUserId, categoryId));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.UpdateAsync(otherUserId, categoryId, new UpdateCategoryRequest { Name = "Hacked" }));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.DeleteAsync(otherUserId, categoryId));
    }

    [Fact]
    public async Task FinanceService_GetByIdUpdateAndDelete_OtherUser_ThrowsForbiddenException()
    {
        // Arrange
        var ownerId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var financeId = Guid.NewGuid();

        var repo = new Mock<IFinanceRepository>();
        repo.Setup(r => r.GetByIdAsync(financeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Finance { Id = financeId, UserId = ownerId, TransactionType = "Expense", Amount = 25m, PaymentMethod = "Card" });

        var service = new FinanceService(repo.Object, Mock.Of<ICategoryRepository>());

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetByIdAsync(otherUserId, financeId));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.UpdateAsync(otherUserId, financeId, new UpdateFinanceRequest { TransactionType = "Expense", Amount = 1m, PaymentMethod = "Card" }));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.DeleteAsync(otherUserId, financeId));
    }

    [Fact]
    public async Task LogSetAsync_ForeignSessionSetId_ThrowsNotFoundException()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        var otherSessionId = Guid.NewGuid();
        var exerciseId = Guid.NewGuid();
        var foreignSetId = Guid.NewGuid();

        var sessionRepo = new Mock<IWorkoutSessionRepository>();
        sessionRepo.Setup(r => r.GetByIdAsync(sessionId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WorkoutSession { Id = sessionId, UserId = userId, IsActive = true, Sets = [] });
        sessionRepo.Setup(r => r.GetSetByIdAsync(foreignSetId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WorkoutSet { Id = foreignSetId, WorkoutSessionId = otherSessionId, ExerciseId = exerciseId });

        var exerciseRepo = new Mock<IExerciseRepository>();
        exerciseRepo.Setup(r => r.GetByIdAsync(exerciseId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Exercise { Id = exerciseId, Name = "Squat" });

        var service = new WorkoutSessionService(
            sessionRepo.Object,
            Mock.Of<IRoutineRepository>(),
            exerciseRepo.Object,
            Mock.Of<IUserRepository>(),
            Mock.Of<IGamificationService>(),
            Mock.Of<IHabitService>());

        // Act & Assert
        await Assert.ThrowsAsync<NotFoundException>(() => service.LogSetAsync(
            sessionId,
            new LogWorkoutSetDto(foreignSetId, exerciseId, 1, SetType.Normal, 100, 5, null, null, true),
            userId));

        sessionRepo.Verify(r => r.AddSetAsync(It.IsAny<WorkoutSet>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task LogSetAsync_ExistingSetUpdatedWithNewExercise_UpdatesExerciseId()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        var oldExerciseId = Guid.NewGuid();
        var newExerciseId = Guid.NewGuid();
        var setId = Guid.NewGuid();

        var existingSet = new WorkoutSet
        {
            Id = setId,
            WorkoutSessionId = sessionId,
            ExerciseId = oldExerciseId,
            SetOrder = 1
        };

        var sessionRepo = new Mock<IWorkoutSessionRepository>();
        sessionRepo.Setup(r => r.GetByIdAsync(sessionId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WorkoutSession { Id = sessionId, UserId = userId, IsActive = true, Sets = [existingSet] });

        var exerciseRepo = new Mock<IExerciseRepository>();
        exerciseRepo.Setup(r => r.GetByIdAsync(newExerciseId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Exercise { Id = newExerciseId, Name = "Incline Press" });

        var service = new WorkoutSessionService(
            sessionRepo.Object,
            Mock.Of<IRoutineRepository>(),
            exerciseRepo.Object,
            Mock.Of<IUserRepository>(),
            Mock.Of<IGamificationService>(),
            Mock.Of<IHabitService>());

        // Act
        var result = await service.LogSetAsync(
            sessionId,
            new LogWorkoutSetDto(setId, newExerciseId, 2, SetType.Normal, 75, 8, 8.5, null, true),
            userId);

        // Assert
        Assert.Equal(newExerciseId, existingSet.ExerciseId);
        Assert.Equal(newExerciseId, result.ExerciseId);
        sessionRepo.Verify(r => r.UpdateSetAsync(existingSet, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetSessionByIdAsync_OrdersSetsByExerciseNameAndSetOrder()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        var bench = new Exercise { Id = Guid.NewGuid(), Name = "Bench Press" };
        var row = new Exercise { Id = Guid.NewGuid(), Name = "Barbell Row" };

        var sessionRepo = new Mock<IWorkoutSessionRepository>();
        sessionRepo.Setup(r => r.GetByIdAsync(sessionId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WorkoutSession
            {
                Id = sessionId,
                UserId = userId,
                Name = "Upper",
                Sets =
                [
                    new WorkoutSet { Id = Guid.NewGuid(), WorkoutSessionId = sessionId, ExerciseId = bench.Id, Exercise = bench, SetOrder = 2 },
                    new WorkoutSet { Id = Guid.NewGuid(), WorkoutSessionId = sessionId, ExerciseId = row.Id, Exercise = row, SetOrder = 2 },
                    new WorkoutSet { Id = Guid.NewGuid(), WorkoutSessionId = sessionId, ExerciseId = bench.Id, Exercise = bench, SetOrder = 1 },
                    new WorkoutSet { Id = Guid.NewGuid(), WorkoutSessionId = sessionId, ExerciseId = row.Id, Exercise = row, SetOrder = 1 }
                ]
            });

        var service = new WorkoutSessionService(
            sessionRepo.Object,
            Mock.Of<IRoutineRepository>(),
            Mock.Of<IExerciseRepository>(),
            Mock.Of<IUserRepository>(),
            Mock.Of<IGamificationService>(),
            Mock.Of<IHabitService>());

        // Act
        var dto = await service.GetSessionByIdAsync(sessionId, userId);

        // Assert
        Assert.Equal(["Barbell Row", "Barbell Row", "Bench Press", "Bench Press"], dto.Sets.Select(s => s.ExerciseName));
        Assert.Equal([1, 2, 1, 2], dto.Sets.Select(s => s.SetOrder));
    }

    [Fact]
    public async Task GeminiApiHelper_PrimaryModelTimesOut_RetriesFallbackModelAndSucceeds()
    {
        // Arrange
        var attempt = 0;
        var handler = new StubHttpMessageHandler((_, _) =>
        {
            attempt++;
            if (attempt == 1)
            {
                throw new TaskCanceledException("Simulated HttpClient request timeout.");
            }

            const string payload = """{"candidates":[{"content":{"parts":[{"text":"{\"ok\":true}"}]}}]}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            });
        });

        var options = new GeminiOptions { ApiKey = "test-key", Model = "gemini-primary" };

        // Act
        var json = await GeminiApiHelper.GenerateJsonTextAsync(
            CreateFactory(handler),
            options,
            Mock.Of<ILogger>(),
            "Return json",
            "test-op",
            CancellationToken.None);

        // Assert
        Assert.Equal(2, handler.CallCount);
        Assert.Equal("{\"ok\":true}", json);
    }

    [Fact]
    public async Task GeminiApiHelper_CallerCancels_PropagatesOperationCanceledWithoutFallback()
    {
        // Arrange
        var handler = new StubHttpMessageHandler((_, ct) =>
            Task.FromCanceled<HttpResponseMessage>(ct));
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var options = new GeminiOptions { ApiKey = "test-key", Model = "gemini-primary" };

        // Act & Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            GeminiApiHelper.GenerateJsonTextAsync(
                CreateFactory(handler),
                options,
                Mock.Of<ILogger>(),
                "Return json",
                "test-op",
                cts.Token));

        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task GeminiApiHelper_AllModelsReturnErrors_OmitsRawUpstreamErrorDetail()
    {
        // Arrange
        var attempt = 0;
        var handler = new StubHttpMessageHandler((_, _) =>
        {
            attempt++;
            if (attempt == 1)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)
                {
                    Content = new StringContent("""{"error":{"message":"INTERNAL_PROJECT_SECRET_LEAK","status":"NOT_FOUND"}}""", Encoding.UTF8, "application/json")
                });
            }

            throw new HttpRequestException("Connection reset");
        });

        var options = new GeminiOptions { ApiKey = "test-key", Model = "gemini-3.5-flash-lite" };

        // Act
        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            GeminiApiHelper.GenerateJsonTextAsync(
                CreateFactory(handler),
                options,
                Mock.Of<ILogger>(),
                "Return json",
                "test-op"));

        // Assert
        Assert.Contains("404", ex.Message);
        Assert.DoesNotContain("INTERNAL_PROJECT_SECRET_LEAK", ex.Message);
    }

    [Fact]
    public async Task RecipeAiService_SanitizesInvalidAndForeignFoodIdsAndKeepsCommunity()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var validPublicFoodId = Guid.NewGuid();
        var foreignPrivateFoodId = Guid.NewGuid();
        var hallucinatedFoodId = Guid.NewGuid();

        var aiPayload = JsonSerializer.Serialize(new
        {
            candidates = new[]
            {
                new
                {
                    content = new
                    {
                        parts = new[]
                        {
                            new
                            {
                                text = JsonSerializer.Serialize(new
                                {
                                    name = "Bowl Proteico",
                                    description = "Con pollo y arroz",
                                    mealType = "Lunch",
                                    dietType = "HighProtein",
                                    prepTimeMinutes = 10,
                                    cookTimeMinutes = 15,
                                    servings = 1,
                                    difficulty = "Easy",
                                    tags = new[] { "Fitness" },
                                    ingredients = new[]
                                    {
                                        new { foodId = (Guid?)validPublicFoodId, customFoodName = "Pollo", cookingState = "Grilled", quantity = 150.0, unit = "g", calories = 240.0, protein = 45.0, carbs = 0.0, fat = 5.0, isOptional = false },
                                        new { foodId = (Guid?)foreignPrivateFoodId, customFoodName = "Salsa secreta", cookingState = "Raw", quantity = 20.0, unit = "g", calories = 40.0, protein = 1.0, carbs = 5.0, fat = 1.5, isOptional = false },
                                        new { foodId = (Guid?)hallucinatedFoodId, customFoodName = "Arroz", cookingState = "Boiled", quantity = 100.0, unit = "g", calories = 130.0, protein = 2.7, carbs = 28.0, fat = 0.3, isOptional = false }
                                    },
                                    steps = new[] { new { stepNumber = 1, instruction = "Cocinar y servir." } }
                                })
                            }
                        }
                    }
                }
            }
        });

        var handler = new StubHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(aiPayload, Encoding.UTF8, "application/json")
        }));

        var foodRepo = new Mock<IFoodRepository>();
        foodRepo.Setup(r => r.GetByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, Food>
            {
                [validPublicFoodId] = new Food { Id = validPublicFoodId, Name = "Pollo", IsCustom = false, UserId = null },
                [foreignPrivateFoodId] = new Food { Id = foreignPrivateFoodId, Name = "Private", IsCustom = true, UserId = otherUserId }
            });

        Recipe? saved = null;
        var recipeRepo = new Mock<IRecipeRepository>();
        recipeRepo.Setup(r => r.CreateAsync(It.IsAny<Recipe>(), It.IsAny<CancellationToken>()))
            .Callback<Recipe, CancellationToken>((r, _) => saved = r)
            .ReturnsAsync((Recipe r, CancellationToken _) => r);

        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(u => u.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = userId, Username = "patron" });

        var service = new RecipeAiService(
            CreateFactory(handler),
            Options.Create(new GeminiOptions { ApiKey = "test-key", Model = "gemini-3.5-flash-lite" }),
            Mock.Of<IPantryRepository>(),
            recipeRepo.Object,
            foodRepo.Object,
            userRepo.Object,
            Mock.Of<ILogger<RecipeAiService>>());

        // Act
        var dto = await service.GenerateRecipeForRemainingMacrosAsync(userId, new MatchMacrosRecipeRequestDto
        {
            RemainingCalories = 500,
            RemainingProtein = 45
        });

        // Assert
        Assert.NotNull(saved);
        Assert.True(saved!.IsCommunity);
        Assert.True(dto.IsCommunity);
        Assert.Equal(validPublicFoodId, saved.Ingredients.Single(i => i.CustomFoodName == "Pollo").FoodId);
        Assert.Null(saved.Ingredients.Single(i => i.CustomFoodName == "Salsa secreta").FoodId);
        Assert.Null(saved.Ingredients.Single(i => i.CustomFoodName == "Arroz").FoodId);
        userRepo.Verify(u => u.GetByIdAsync(userId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GlobalExceptionHandler_BadHttpRequestExceptionInProduction_Returns400ProblemDetailsWithoutLeak()
    {
        // Arrange
        var env = new Mock<IHostEnvironment>();
        env.Setup(e => e.EnvironmentName).Returns(Environments.Production);
        var handler = new GlobalExceptionHandler(Mock.Of<ILogger<GlobalExceptionHandler>>(), env.Object);

        var context = new DefaultHttpContext();
        context.Request.Path = "/api/recipes";
        context.Response.Body = new MemoryStream();

        // Act
        var handled = await handler.TryHandleAsync(
            context,
            new BadHttpRequestException("System.Text.Json.JsonException internal token detail", StatusCodes.Status400BadRequest),
            CancellationToken.None);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        using var doc = await JsonDocument.ParseAsync(context.Response.Body);

        // Assert
        Assert.True(handled);
        Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
        Assert.Equal(400, doc.RootElement.GetProperty("status").GetInt32());
        Assert.DoesNotContain("JsonException", doc.RootElement.GetProperty("detail").GetString() ?? string.Empty);
    }

    [Fact]
    public async Task GlobalExceptionHandler_ForbiddenException_Returns403ProblemDetails()
    {
        // Arrange
        var env = new Mock<IHostEnvironment>();
        env.Setup(e => e.EnvironmentName).Returns(Environments.Production);
        var handler = new GlobalExceptionHandler(Mock.Of<ILogger<GlobalExceptionHandler>>(), env.Object);

        var context = new DefaultHttpContext();
        context.Request.Path = "/api/categories/1";
        context.Response.Body = new MemoryStream();

        // Act
        var handled = await handler.TryHandleAsync(
            context,
            new ForbiddenException("Sin acceso"),
            CancellationToken.None);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        using var doc = await JsonDocument.ParseAsync(context.Response.Body);

        // Assert
        Assert.True(handled);
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
        Assert.Equal("Forbidden", doc.RootElement.GetProperty("title").GetString());
        Assert.Equal("Sin acceso", doc.RootElement.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task GlobalExceptionHandler_UnhandledExceptionInProduction_ReturnsSpanish500WithoutInternalDetails()
    {
        // Arrange
        var env = new Mock<IHostEnvironment>();
        env.Setup(e => e.EnvironmentName).Returns(Environments.Production);
        var handler = new GlobalExceptionHandler(Mock.Of<ILogger<GlobalExceptionHandler>>(), env.Object);

        var context = new DefaultHttpContext();
        context.Request.Path = "/api/auth/register";
        context.Response.Body = new MemoryStream();

        // Act
        var handled = await handler.TryHandleAsync(
            context,
            new InvalidOperationException("sensitive database detail"),
            CancellationToken.None);

        context.Response.Body.Seek(0, SeekOrigin.Begin);
        using var doc = await JsonDocument.ParseAsync(context.Response.Body);

        // Assert
        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        var detail = doc.RootElement.GetProperty("detail").GetString() ?? string.Empty;
        Assert.Contains("Ocurrió un error inesperado", detail);
        Assert.DoesNotContain("sensitive database detail", detail);
    }
}
