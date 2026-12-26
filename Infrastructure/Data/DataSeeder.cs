using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Nexodus_Back.Core.Entities;

namespace Nexodus_Back.Infrastructure.Data;

/// <summary>
/// Seeds initial static data into the database asynchronously.
/// </summary>
public static class DataSeeder
{
    public static async Task SeedExercisesAsync(NexodusDbContext context, string contentRootPath, ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        if (await context.Exercises.AnyAsync(e => e.Category == null || e.Category != "stretching", cancellationToken))
        {
            return; // Ya hay datos
        }

        var candidates = new[]
        {
            Path.Combine(contentRootPath, "BD", "Esquemas", "exercises.json"),
            Path.Combine(AppContext.BaseDirectory, "BD", "Esquemas", "exercises.json"),
            Path.Combine(contentRootPath, "BD", "exercises.json")
        };

        var filePath = candidates.FirstOrDefault(File.Exists);
        if (string.IsNullOrEmpty(filePath))
        {
            logger?.LogWarning("DataSeeder: exercises.json no encontrado en {Path}", candidates[0]);
            return;
        }

        var jsonData = await File.ReadAllTextAsync(filePath, cancellationToken);
        using var jsonDoc = JsonDocument.Parse(jsonData);
        
        var exercisesArray = jsonDoc.RootElement.GetProperty("exercises").EnumerateArray();
        var exercisesToInsert = new List<Exercise>();

        foreach (var exElem in exercisesArray)
        {
            var externalId = exElem.GetProperty("id").GetString() ?? "";
            
            // Extraer las instrucciones y unirlas si es un arreglo
            string? instructionsStr = null;
            if (exElem.TryGetProperty("instructions", out var instructionsElem) && instructionsElem.ValueKind == JsonValueKind.Array)
            {
                var instructionsList = new List<string>();
                foreach (var inst in instructionsElem.EnumerateArray())
                {
                    instructionsList.Add(inst.GetString() ?? "");
                }
                instructionsStr = string.Join("\n", instructionsList);
            }

            var exercise = new Exercise
            {
                Id = Guid.NewGuid(),
                ExternalId = externalId,
                Name = exElem.GetProperty("name").GetString() ?? "",
                BodyPart = exElem.TryGetProperty("bodyPart", out var bp) ? bp.GetString() : null,
                Muscle = exElem.TryGetProperty("muscle", out var mu) ? mu.GetString() : null,
                Equipment = exElem.TryGetProperty("equipment", out var eq) ? eq.GetString() : null,
                Category = exElem.TryGetProperty("category", out var cat) ? cat.GetString() : null,
                Instructions = instructionsStr,
                GifS3Key = $"{externalId}.gif",
                ThumbS3Key = $"{externalId}.thumb.webp"
            };

            exercisesToInsert.Add(exercise);
        }

        await context.Exercises.AddRangeAsync(exercisesToInsert, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        logger?.LogInformation("DataSeeder: {Count} ejercicios insertados exitosamente.", exercisesToInsert.Count);
    }

    public static async Task SeedStretchingExercisesAsync(NexodusDbContext context, string contentRootPath, ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        var filePath = Path.Combine(contentRootPath, "BD", "Esquemas", "stretching-exercises.json");
        if (!File.Exists(filePath))
        {
            filePath = Path.Combine(AppContext.BaseDirectory, "BD", "Esquemas", "stretching-exercises.json");
        }

        if (!File.Exists(filePath))
        {
            logger?.LogWarning("DataSeeder: stretching-exercises.json no encontrado en {Path}", filePath);
            return;
        }

        var jsonData = await File.ReadAllTextAsync(filePath, cancellationToken);
        using var jsonDoc = JsonDocument.Parse(jsonData);
        if (!jsonDoc.RootElement.TryGetProperty("exercises", out var exercisesArray) ||
            exercisesArray.ValueKind != JsonValueKind.Array)
        {
            logger?.LogWarning("DataSeeder: stretching-exercises.json no contiene un arreglo 'exercises'.");
            return;
        }

        var existingExercises = await context.Exercises
            .ToDictionaryAsync(e => e.ExternalId, e => e, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var toInsert = new List<Exercise>();
        var updatedCount = 0;

        foreach (var exElem in exercisesArray.EnumerateArray())
        {
            var externalId = exElem.TryGetProperty("externalId", out var eid) ? eid.GetString() : null;
            var name = exElem.TryGetProperty("name", out var nm) ? nm.GetString() : null;
            if (string.IsNullOrWhiteSpace(externalId) || string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var bodyPart = exElem.TryGetProperty("bodyPart", out var bp) ? bp.GetString() : "full body";
            var muscle = exElem.TryGetProperty("muscle", out var mu) ? mu.GetString() : "spine";
            var equipment = exElem.TryGetProperty("equipment", out var eq) ? eq.GetString() : "bodyweight";
            var instructions = exElem.TryGetProperty("instructions", out var inst) ? inst.GetString() : null;
            var gifS3Key = exElem.TryGetProperty("gifS3Key", out var gk) ? gk.GetString() : $"{externalId}.gif";
            var thumbS3Key = exElem.TryGetProperty("thumbS3Key", out var tk) ? tk.GetString() : $"{externalId}.thumb.webp";

            if (existingExercises.TryGetValue(externalId, out var existing))
            {
                if (!string.Equals(existing.Category, "stretching", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                bool changed = false;
                if (existing.GifS3Key != gifS3Key) { existing.GifS3Key = gifS3Key; changed = true; }
                if (existing.ThumbS3Key != thumbS3Key) { existing.ThumbS3Key = thumbS3Key; changed = true; }
                if (string.IsNullOrWhiteSpace(existing.Instructions) && !string.IsNullOrWhiteSpace(instructions))
                {
                    existing.Instructions = instructions;
                    changed = true;
                }
                if (changed) updatedCount++;
            }
            else
            {
                var created = new Exercise
                {
                    Id = Guid.NewGuid(),
                    ExternalId = externalId,
                    Name = name,
                    BodyPart = bodyPart,
                    Muscle = muscle,
                    Equipment = equipment,
                    Category = "stretching",
                    Instructions = instructions,
                    GifS3Key = gifS3Key,
                    ThumbS3Key = thumbS3Key
                };
                toInsert.Add(created);
                existingExercises[externalId] = created;
            }
        }

        if (toInsert.Count > 0)
        {
            await context.Exercises.AddRangeAsync(toInsert, cancellationToken);
        }

        if (toInsert.Count > 0 || updatedCount > 0)
        {
            await context.SaveChangesAsync(cancellationToken);
            logger?.LogInformation(
                "DataSeeder: {Inserted} ejercicios de estiramiento insertados y {Updated} actualizados desde stretching-exercises.json.",
                toInsert.Count,
                updatedCount);
        }
    }

    public static async Task SeedFoodCategoriesAsync(NexodusDbContext context, ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        // 1. Asegurar que las categorías de comida existan
        var existingCategories = await context.Categories
            .Where(c => c.UserId == null && c.Type == "Food")
            .ToListAsync(cancellationToken);

        var systemCategories = new (string Name, string Description)[]
        {
            ("Carnes", "Carne de res, pollo, pavo, cerdo y carnes rojas o blancas"),
            ("Pescados y Mariscos", "Pescados blancos, salmón, atún, camarones y mariscos"),
            ("Verduras", "Verduras, hortalizas y vegetales frescos o cocidos"),
            ("Frutas", "Frutas frescas, bayas, plátanos, manzanas y cítricos"),
            ("Lácteos y Huevos", "Huevos, leche, quesos, yogur griego y requesón"),
            ("Cereales y Granos", "Arroz, avena, pasta, pan integral, quinoa y cereales"),
            ("Legumbres", "Frijoles, lentejas, garbanzos, soya y habas"),
            ("Frutos Secos y Semillas", "Nueces, almendras, cacahuates, chía y linaza"),
            ("Grasas y Aceites", "Aceite de oliva, aguacate, mantequilla y aceites saludables"),
            ("Bebidas", "Agua, café, té, infusiones y bebidas sin azúcar"),
            ("Suplementos", "Proteína en polvo (whey), creatina, multivitaminas y aminoácidos"),
            ("Snacks y Dulces", "Barras de proteína, botanas, galletas y chocolates"),
            ("Otros", "Condimentos, especias, aderezos y alimentos varios")
        };

        var now = DateTime.UtcNow;
        var toInsert = new List<Category>();

        foreach (var (name, desc) in systemCategories)
        {
            var found = existingCategories.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (found == null)
            {
                var newCat = new Category
                {
                    Id = Guid.NewGuid(),
                    UserId = null,
                    Name = name,
                    Description = desc,
                    Type = "Food",
                    CreatedAt = now,
                    UpdatedAt = now
                };
                toInsert.Add(newCat);
                existingCategories.Add(newCat);
            }
        }

        if (toInsert.Count > 0)
        {
            await context.Categories.AddRangeAsync(toInsert, cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            logger?.LogInformation("DataSeeder: {Count} categorías de comida insertadas exitosamente.", toInsert.Count);
        }

        // 2. Asociar categorías a los alimentos existentes que tengan Category null
        var foodsWithoutCategory = await context.Foods
            .Where(f => f.CategoryId == null && string.IsNullOrEmpty(f.Category))
            .ToListAsync(cancellationToken);

        if (foodsWithoutCategory.Count > 0)
        {
            var catMap = existingCategories.ToDictionary(c => c.Name.ToLower(), c => c);

            foreach (var food in foodsWithoutCategory)
            {
                var n = food.Name.ToLower();
                string targetCat = "Otros";

                if (n.Contains("pollo") || n.Contains("res") || n.Contains("carne") || n.Contains("cerdo")) targetCat = "Carnes";
                else if (n.Contains("atún") || n.Contains("salmón") || n.Contains("pescado") || n.Contains("marisco")) targetCat = "Pescados y Mariscos";
                else if (n.Contains("huevo") || n.Contains("yogur") || n.Contains("leche") || n.Contains("queso")) targetCat = "Lácteos y Huevos";
                else if (n.Contains("arroz") || n.Contains("avena") || n.Contains("pan") || n.Contains("pasta") || n.Contains("grano")) targetCat = "Cereales y Granos";
                else if (n.Contains("manzana") || n.Contains("plátano") || n.Contains("fruta") || n.Contains("fresa")) targetCat = "Frutas";
                else if (n.Contains("aguacate") || n.Contains("aceite")) targetCat = "Grasas y Aceites";
                else if (n.Contains("proteína") || n.Contains("whey") || n.Contains("creatina")) targetCat = "Suplementos";
                else if (n.Contains("clorets") || n.Contains("dulce") || n.Contains("snack")) targetCat = "Snacks y Dulces";

                if (catMap.TryGetValue(targetCat.ToLower(), out var catObj))
                {
                    food.CategoryId = catObj.Id;
                    food.Category = catObj.Name;
                }
            }

            await context.SaveChangesAsync(cancellationToken);
            logger?.LogInformation("DataSeeder: {Count} alimentos existentes actualizados con su categoría.", foodsWithoutCategory.Count);
        }
    }

    public static async Task SeedFoodsAsync(NexodusDbContext context, ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        if (await context.Foods.AnyAsync(f => f.UserId == null, cancellationToken))
        {
            return; // Ya hay alimentos públicos del sistema en la base de datos
        }

        var defaultFoods = new List<Food>
        {
            new() { Id = Guid.NewGuid(), Name = "Pechuga de Pollo Cocida", Brand = "Genérico", Barcode = "7501000111222", ServingSize = 100, ServingUnit = "g", Calories = 165, Protein = 31, Carbs = 0, Fat = 3.6, SodiumMg = 74, PotassiumMg = 256, IsCustom = false },
            new() { Id = Guid.NewGuid(), Name = "Huevo Entero Cocido", Brand = "Genérico", Barcode = "7501000111223", ServingSize = 100, ServingUnit = "g", Calories = 155, Protein = 13, Carbs = 1.1, Fat = 11, SodiumMg = 124, PotassiumMg = 126, IsCustom = false },
            new() { Id = Guid.NewGuid(), Name = "Avena en Hojuelas", Brand = "Quaker", Barcode = "7501000111224", ServingSize = 100, ServingUnit = "g", Calories = 389, Protein = 16.9, Carbs = 66.3, Fat = 6.9, Fiber = 10.6, SodiumMg = 2, PotassiumMg = 429, IsCustom = false },
            new() { Id = Guid.NewGuid(), Name = "Arroz Blanco Cocido", Brand = "Genérico", Barcode = "7501000111225", ServingSize = 100, ServingUnit = "g", Calories = 130, Protein = 2.7, Carbs = 28.2, Fat = 0.3, Fiber = 0.4, SodiumMg = 1, PotassiumMg = 35, IsCustom = false },
            new() { Id = Guid.NewGuid(), Name = "Atún en Agua Drenado", Brand = "Dolores", Barcode = "7501000111226", ServingSize = 100, ServingUnit = "g", Calories = 116, Protein = 25.5, Carbs = 0, Fat = 1, SodiumMg = 334, PotassiumMg = 237, IsCustom = false },
            new() { Id = Guid.NewGuid(), Name = "Plátano Maduro", Brand = "Genérico", Barcode = "7501000111227", ServingSize = 100, ServingUnit = "g", Calories = 89, Protein = 1.1, Carbs = 22.8, Fat = 0.3, Fiber = 2.6, SodiumMg = 1, PotassiumMg = 358, IsCustom = false },
            new() { Id = Guid.NewGuid(), Name = "Manzana Roja", Brand = "Genérico", Barcode = "7501000111228", ServingSize = 100, ServingUnit = "g", Calories = 52, Protein = 0.3, Carbs = 13.8, Fat = 0.2, Fiber = 2.4, SodiumMg = 1, PotassiumMg = 107, IsCustom = false },
            new() { Id = Guid.NewGuid(), Name = "Proteína Whey Vainilla", Brand = "Optimum Nutrition", Barcode = "748927028669", ServingSize = 30, ServingUnit = "g", Calories = 120, Protein = 24, Carbs = 3, Fat = 1.5, SodiumMg = 130, PotassiumMg = 160, IsCustom = false },
            new() { Id = Guid.NewGuid(), Name = "Carne de Res Molida Magra (90/10)", Brand = "Genérico", Barcode = "7501000111229", ServingSize = 100, ServingUnit = "g", Calories = 176, Protein = 26, Carbs = 0, Fat = 10, SodiumMg = 66, PotassiumMg = 350, IsCustom = false },
            new() { Id = Guid.NewGuid(), Name = "Salmón Fresco a la Plancha", Brand = "Genérico", Barcode = "7501000111230", ServingSize = 100, ServingUnit = "g", Calories = 206, Protein = 22, Carbs = 0, Fat = 12, SodiumMg = 59, PotassiumMg = 384, IsCustom = false },
            new() { Id = Guid.NewGuid(), Name = "Yogur Griego Natural Sin Azúcar", Brand = "Chobani", Barcode = "7501000111231", ServingSize = 100, ServingUnit = "g", Calories = 59, Protein = 10, Carbs = 3.6, Fat = 0.4, SodiumMg = 36, PotassiumMg = 141, IsCustom = false },
            new() { Id = Guid.NewGuid(), Name = "Aguacate Hass", Brand = "Genérico", Barcode = "7501000111232", ServingSize = 100, ServingUnit = "g", Calories = 160, Protein = 2, Carbs = 8.5, Fat = 14.7, Fiber = 6.7, SodiumMg = 7, PotassiumMg = 485, IsCustom = false }
        };

        await context.Foods.AddRangeAsync(defaultFoods, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        logger?.LogInformation("DataSeeder: {Count} alimentos base insertados exitosamente.", defaultFoods.Count);
    }

    public static async Task SeedRecipesAsync(NexodusDbContext context, ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        if (await context.Recipes.AnyAsync(r => r.UserId == null, cancellationToken))
        {
            return; // Ya hay recetas públicas del sistema en la base de datos
        }

        var baseRecipes = new List<Recipe>
        {
            new()
            {
                Id = Guid.NewGuid(),
                UserId = null,
                Name = "Bowl Mediterráneo de Pollo y Arroz",
                Description = "Plato completo alto en proteína y carbohidratos complejos, perfecto para comidas post-entrenamiento.",
                MealType = "Lunch",
                DietType = "HighProtein",
                PrepTimeMinutes = 10,
                CookTimeMinutes = 20,
                Servings = 1,
                TotalCalories = 585,
                TotalProtein = 51,
                TotalCarbs = 47,
                TotalFat = 21,
                Difficulty = "Easy",
                IsCommunity = true,
                Tags = "[\"PostWorkout\",\"AltoEnProteína\",\"Fácil\"]",
                ImageUrl = "https://images.unsplash.com/photo-1546069901-ba9599a7e63c?auto=format&fit=crop&w=800&q=80",
                Ingredients =
                [
                    new RecipeIngredient { Id = Guid.NewGuid(), CustomFoodName = "Pechuga de pollo", CookingState = "Grilled", Quantity = 150, Unit = "g", Calories = 247, Protein = 46.5, Carbs = 0, Fat = 5.4 },
                    new RecipeIngredient { Id = Guid.NewGuid(), CustomFoodName = "Arroz blanco", CookingState = "Boiled", Quantity = 150, Unit = "g", Calories = 195, Protein = 4.0, Carbs = 42.3, Fat = 0.5 },
                    new RecipeIngredient { Id = Guid.NewGuid(), CustomFoodName = "Aguacate Hass", CookingState = "Raw", Quantity = 50, Unit = "g", Calories = 80, Protein = 1.0, Carbs = 4.2, Fat = 7.3 },
                    new RecipeIngredient { Id = Guid.NewGuid(), CustomFoodName = "Aceite de oliva virgen extra", CookingState = "Raw", Quantity = 7, Unit = "g", Calories = 63, Protein = 0, Carbs = 0, Fat = 7.0 }
                ],
                Steps =
                [
                    new RecipeStep { Id = Guid.NewGuid(), StepNumber = 1, Instruction = "Cocer el arroz blanco al vapor con un toque de sal." },
                    new RecipeStep { Id = Guid.NewGuid(), StepNumber = 2, Instruction = "Salpimentar la pechuga de pollo y sellar a la plancha a fuego medio-alto 5 minutos por lado." },
                    new RecipeStep { Id = Guid.NewGuid(), StepNumber = 3, Instruction = "Cortar el aguacate en láminas." },
                    new RecipeStep { Id = Guid.NewGuid(), StepNumber = 4, Instruction = "Servir el arroz de base en un bowl, montar el pollo en tiras, el aguacate y aderezar con el aceite de oliva." }
                ]
            },
            new()
            {
                Id = Guid.NewGuid(),
                UserId = null,
                Name = "Omelette Fitness con Espinacas y Queso",
                Description = "Desayuno cetogénico y proteico rápido de preparar con claras, huevo entero y verduras frescas.",
                MealType = "Breakfast",
                DietType = "HighProtein",
                PrepTimeMinutes = 5,
                CookTimeMinutes = 8,
                Servings = 1,
                TotalCalories = 335,
                TotalProtein = 32,
                TotalCarbs = 4,
                TotalFat = 20,
                Difficulty = "Easy",
                IsCommunity = true,
                Tags = "[\"Desayuno\",\"Keto\",\"Rápido\"]",
                ImageUrl = "https://images.unsplash.com/photo-1525351484163-7529414344d8?auto=format&fit=crop&w=800&q=80",
                Ingredients =
                [
                    new RecipeIngredient { Id = Guid.NewGuid(), CustomFoodName = "Huevo entero", CookingState = "Fried", Quantity = 100, Unit = "g", Calories = 155, Protein = 13.0, Carbs = 1.1, Fat = 11.0 },
                    new RecipeIngredient { Id = Guid.NewGuid(), CustomFoodName = "Claras de huevo", CookingState = "Fried", Quantity = 100, Unit = "g", Calories = 52, Protein = 11.0, Carbs = 0.7, Fat = 0.2 },
                    new RecipeIngredient { Id = Guid.NewGuid(), CustomFoodName = "Queso panela", CookingState = "Raw", Quantity = 40, Unit = "g", Calories = 110, Protein = 7.5, Carbs = 1.2, Fat = 8.5 },
                    new RecipeIngredient { Id = Guid.NewGuid(), CustomFoodName = "Espinaca tierna", CookingState = "Raw", Quantity = 40, Unit = "g", Calories = 9, Protein = 1.1, Carbs = 1.4, Fat = 0.1 }
                ],
                Steps =
                [
                    new RecipeStep { Id = Guid.NewGuid(), StepNumber = 1, Instruction = "Batir los huevos enteros junto a las claras con una pizca de sal marina." },
                    new RecipeStep { Id = Guid.NewGuid(), StepNumber = 2, Instruction = "Verter la mezcla en una sartén antiadherente precalentada con spray de oliva." },
                    new RecipeStep { Id = Guid.NewGuid(), StepNumber = 3, Instruction = "Colocar las espinacas y el queso panela en cubos sobre la mitad del omelette." },
                    new RecipeStep { Id = Guid.NewGuid(), StepNumber = 4, Instruction = "Plegar por la mitad con espátula y dejar dorar por 1 minuto más." }
                ]
            },
            new()
            {
                Id = Guid.NewGuid(),
                UserId = null,
                Name = "Avena Nocturna Proteica con Plátano",
                Description = "Desayuno que se deja listo desde la noche anterior; saciante, dulce natural y rico en fibra.",
                MealType = "Breakfast",
                DietType = "Standard",
                PrepTimeMinutes = 5,
                CookTimeMinutes = 0,
                Servings = 1,
                TotalCalories = 430,
                TotalProtein = 35,
                TotalCarbs = 62,
                TotalFat = 5.5,
                Difficulty = "Easy",
                IsCommunity = true,
                Tags = "[\"Prep\",\"Dulce\",\"Fibra\"]",
                ImageUrl = "https://images.unsplash.com/photo-1517673132405-a56a62b18caf?auto=format&fit=crop&w=800&q=80",
                Ingredients =
                [
                    new RecipeIngredient { Id = Guid.NewGuid(), CustomFoodName = "Avena en hojuelas", CookingState = "Raw", Quantity = 50, Unit = "g", Calories = 195, Protein = 8.5, Carbs = 33.2, Fat = 3.5 },
                    new RecipeIngredient { Id = Guid.NewGuid(), CustomFoodName = "Proteína Whey Vainilla", CookingState = "Raw", Quantity = 30, Unit = "g", Calories = 120, Protein = 24.0, Carbs = 3.0, Fat = 1.5 },
                    new RecipeIngredient { Id = Guid.NewGuid(), CustomFoodName = "Plátano maduro", CookingState = "Raw", Quantity = 80, Unit = "g", Calories = 71, Protein = 0.9, Carbs = 18.2, Fat = 0.2 },
                    new RecipeIngredient { Id = Guid.NewGuid(), CustomFoodName = "Leche vegetal sin azúcar", CookingState = "Raw", Quantity = 150, Unit = "ml", Calories = 45, Protein = 1.5, Carbs = 4.0, Fat = 1.2 }
                ],
                Steps =
                [
                    new RecipeStep { Id = Guid.NewGuid(), StepNumber = 1, Instruction = "En un tarro hermético, mezclar la avena en hojuelas con el scoop de proteína whey." },
                    new RecipeStep { Id = Guid.NewGuid(), StepNumber = 2, Instruction = "Verter la leche vegetal y mezclar vigorosamente con una cuchara hasta disolver grumos." },
                    new RecipeStep { Id = Guid.NewGuid(), StepNumber = 3, Instruction = "Tapar y guardar en el refrigerador durante al menos 4 horas (idealmente toda la noche)." },
                    new RecipeStep { Id = Guid.NewGuid(), StepNumber = 4, Instruction = "Por la mañana, destapar y decorar con las rodajas de plátano fresco." }
                ]
            },
            new()
            {
                Id = Guid.NewGuid(),
                UserId = null,
                Name = "Salmón a la Plancha con Papas Asadas",
                Description = "Cena gourmet saludable rica en ácidos grasos Omega-3 y micronutrientes para regeneración celular.",
                MealType = "Dinner",
                DietType = "Standard",
                PrepTimeMinutes = 10,
                CookTimeMinutes = 20,
                Servings = 1,
                TotalCalories = 515,
                TotalProtein = 42,
                TotalCarbs = 31,
                TotalFat = 23,
                Difficulty = "Medium",
                IsCommunity = true,
                Tags = "[\"Omega3\",\"CenaSaludable\",\"Antiinflamatorio\"]",
                ImageUrl = "https://images.unsplash.com/photo-1467003909585-2f8a72700288?auto=format&fit=crop&w=800&q=80",
                Ingredients =
                [
                    new RecipeIngredient { Id = Guid.NewGuid(), CustomFoodName = "Filete de salmón fresco", CookingState = "Grilled", Quantity = 180, Unit = "g", Calories = 370, Protein = 39.6, Carbs = 0, Fat = 21.6 },
                    new RecipeIngredient { Id = Guid.NewGuid(), CustomFoodName = "Papas cocidas", CookingState = "Boiled", Quantity = 150, Unit = "g", Calories = 130, Protein = 2.8, Carbs = 29.5, Fat = 0.2 },
                    new RecipeIngredient { Id = Guid.NewGuid(), CustomFoodName = "Aceite de oliva", CookingState = "Grilled", Quantity = 5, Unit = "g", Calories = 45, Protein = 0, Carbs = 0, Fat = 5.0 }
                ],
                Steps =
                [
                    new RecipeStep { Id = Guid.NewGuid(), StepNumber = 1, Instruction = "Cortar las papas en gajos y cocerlas ligeramente o dorarlas en sartén/airfryer con especias." },
                    new RecipeStep { Id = Guid.NewGuid(), StepNumber = 2, Instruction = "Sazonar el filete de salmón con sal, pimienta negra y unas gotas de limón." },
                    new RecipeStep { Id = Guid.NewGuid(), StepNumber = 3, Instruction = "Cocinar el salmón en sartén con el aceite de oliva durante 4 minutos del lado de la piel y 3 minutos del otro lado." },
                    new RecipeStep { Id = Guid.NewGuid(), StepNumber = 4, Instruction = "Emplatar el salmón crujiente acompañado de las papas asadas calientes." }
                ]
            }
        };

        await context.Recipes.AddRangeAsync(baseRecipes, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        logger?.LogInformation("DataSeeder: {Count} recetas base insertadas exitosamente.", baseRecipes.Count);
    }
}
