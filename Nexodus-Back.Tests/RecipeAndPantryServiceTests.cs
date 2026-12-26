using Moq;
using Nexodus_Back.Application.DTOs.Diet;
using Nexodus_Back.Application.Services;
using Nexodus_Back.Core.Entities;
using Nexodus_Back.Core.Exceptions;
using Nexodus_Back.Core.Interfaces;
using Microsoft.Extensions.Logging;

namespace Nexodus_Back.Tests;

[Trait("Category", "DietSecurity")]
public class RecipeAndPantryServiceTests
{
    private static RecipeService CreateRecipeService(
        Mock<IRecipeRepository> recipeRepo,
        Mock<IMealRepository>? mealRepo = null,
        Mock<IUserRepository>? userRepo = null,
        Mock<IFoodRepository>? foodRepo = null,
        Mock<IPantryRepository>? pantryRepo = null)
    {
        return new RecipeService(
            recipeRepo.Object,
            (mealRepo ?? new Mock<IMealRepository>()).Object,
            (userRepo ?? new Mock<IUserRepository>()).Object,
            (foodRepo ?? new Mock<IFoodRepository>()).Object,
            (pantryRepo ?? new Mock<IPantryRepository>()).Object,
            Mock.Of<ILogger<RecipeService>>());
    }

    [Fact]
    public async Task GetByIdAsync_OtherUsersPrivateRecipe_ThrowsForbiddenException()
    {
        // Arrange
        var ownerId = Guid.NewGuid();
        var attackerId = Guid.NewGuid();
        var recipeId = Guid.NewGuid();

        var recipeRepo = new Mock<IRecipeRepository>();
        recipeRepo.Setup(r => r.GetByIdAsync(recipeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Recipe
            {
                Id = recipeId,
                UserId = ownerId,
                Name = "Secret Keto Bowl",
                IsCommunity = false
            });

        var service = CreateRecipeService(recipeRepo);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.GetByIdAsync(recipeId, attackerId));
    }

    [Fact]
    public async Task GetByIdAsync_OtherUsersCommunityRecipe_ReturnsRecipe()
    {
        // Arrange
        var ownerId = Guid.NewGuid();
        var viewerId = Guid.NewGuid();
        var recipeId = Guid.NewGuid();

        var recipeRepo = new Mock<IRecipeRepository>();
        recipeRepo.Setup(r => r.GetByIdAsync(recipeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Recipe
            {
                Id = recipeId,
                UserId = ownerId,
                Name = "Community Oats",
                IsCommunity = true,
                User = new User { Id = ownerId, Username = "chef" }
            });
        recipeRepo.Setup(r => r.GetVariantsAsync(recipeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var service = CreateRecipeService(recipeRepo);

        // Act
        var dto = await service.GetByIdAsync(recipeId, viewerId);

        // Assert
        Assert.Equal("Community Oats", dto.Name);
        Assert.True(dto.IsCommunity);
    }

    [Fact]
    public async Task LogRecipeAsMealAsync_OtherUsersPrivateRecipe_ThrowsForbiddenException()
    {
        // Arrange
        var ownerId = Guid.NewGuid();
        var attackerId = Guid.NewGuid();
        var recipeId = Guid.NewGuid();

        var recipeRepo = new Mock<IRecipeRepository>();
        recipeRepo.Setup(r => r.GetByIdAsync(recipeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Recipe
            {
                Id = recipeId,
                UserId = ownerId,
                Name = "Private Recipe",
                IsCommunity = false,
                Servings = 1
            });

        var service = CreateRecipeService(recipeRepo);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.LogRecipeAsMealAsync(attackerId, new LogRecipeAsMealDto
            {
                RecipeId = recipeId,
                Date = "2026-12-17",
                MealType = "Lunch",
                Servings = 1
            }));
    }

    [Fact]
    public async Task GetVariantsAsync_ExcludesOtherUsersPrivateVariants()
    {
        // Arrange
        var parentId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var callerId = Guid.NewGuid();

        var recipeRepo = new Mock<IRecipeRepository>();
        recipeRepo.Setup(r => r.GetByIdAsync(parentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Recipe
            {
                Id = parentId,
                UserId = null,
                IsCommunity = true,
                Name = "Official Base"
            });
        recipeRepo.Setup(r => r.GetVariantsAsync(parentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new Recipe { Id = Guid.NewGuid(), UserId = ownerId, ParentRecipeId = parentId, IsCommunity = false, Name = "Other Private" },
                new Recipe { Id = Guid.NewGuid(), UserId = callerId, ParentRecipeId = parentId, IsCommunity = false, Name = "Caller Private" },
                new Recipe { Id = Guid.NewGuid(), UserId = ownerId, ParentRecipeId = parentId, IsCommunity = true, Name = "Public Variant" }
            ]);

        var service = CreateRecipeService(recipeRepo);

        // Act
        var variants = await service.GetVariantsAsync(parentId, callerId);

        // Assert
        Assert.Equal(2, variants.Count);
        Assert.DoesNotContain(variants, v => v.Name == "Other Private");
    }

    [Fact]
    public async Task AddPantryItemAsync_WithValidPublicFood_DoesNotAttachFoodNavigationAndNormalizesUtc()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var foodId = Guid.NewGuid();
        var pantryRepo = new Mock<IPantryRepository>();
        var foodRepo = new Mock<IFoodRepository>();
        var userRepo = new Mock<IUserRepository>();

        userRepo.Setup(u => u.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = userId, Username = "patron", Email = "patron@nexodus.app" });
        foodRepo.Setup(f => f.GetByIdAsync(foodId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Food { Id = foodId, Name = "Pollo", Calories = 165, IsCustom = false });

        PantryItem? captured = null;
        bool foodWasNullDuringCreate = false;
        pantryRepo.Setup(p => p.CreateAsync(It.IsAny<PantryItem>(), It.IsAny<CancellationToken>()))
            .Callback<PantryItem, CancellationToken>((item, _) =>
            {
                foodWasNullDuringCreate = item.Food == null;
                captured = item;
            })
            .ReturnsAsync((PantryItem item, CancellationToken _) => item);

        var service = new PantryService(pantryRepo.Object, foodRepo.Object, userRepo.Object);
        var unspecifiedExpiration = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Unspecified);

        // Act
        var result = await service.AddItemAsync(userId, new CreatePantryItemDto
        {
            FoodId = foodId,
            Name = "Pechuga",
            Quantity = 500,
            Unit = "g",
            Category = "Protein",
            ExpirationDate = unspecifiedExpiration
        });

        // Assert
        Assert.NotNull(captured);
        Assert.Equal(foodId, captured!.FoodId);
        Assert.True(foodWasNullDuringCreate); // Ensures detached Food entity is not attached before CreateAsync.
        Assert.Equal(DateTimeKind.Utc, captured.ExpirationDate!.Value.Kind);
        Assert.Equal(165, result.CaloriesPer100g);
    }

    [Fact]
    public async Task AddPantryItemAsync_WithOtherUsersPrivateFood_ThrowsForbiddenException()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var foodId = Guid.NewGuid();

        var pantryRepo = new Mock<IPantryRepository>();
        var foodRepo = new Mock<IFoodRepository>();
        var userRepo = new Mock<IUserRepository>();

        userRepo.Setup(u => u.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new User { Id = userId, Username = "patron", Email = "patron@nexodus.app" });
        foodRepo.Setup(f => f.GetByIdAsync(foodId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Food { Id = foodId, Name = "Secret Mix", IsCustom = true, UserId = ownerId });

        var service = new PantryService(pantryRepo.Object, foodRepo.Object, userRepo.Object);

        // Act & Assert
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.AddItemAsync(userId, new CreatePantryItemDto
            {
                FoodId = foodId,
                Name = "Secret Mix",
                Quantity = 100,
                Unit = "g"
            }));
    }
}
