-- ============================================================================
-- Nexodus Backend - Esquema completo PostgreSQL alineado con EF Core (31 tablas)
-- Idempotente y compatible con __EFMigrationsHistory (desde cero)
-- ============================================================================

CREATE TABLE IF NOT EXISTS "Users" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "Username" VARCHAR(50) NOT NULL,
    "Email" VARCHAR(100) NOT NULL,
    "PasswordHash" VARCHAR(255) NOT NULL,
    "PhoneNumber" VARCHAR(20) NULL,
    "Role" VARCHAR(50) NOT NULL DEFAULT 'User',
    "Weight" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Height" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Dieta" BOOLEAN NOT NULL DEFAULT FALSE,
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Users_Email" ON "Users"("Email");
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Users_Username" ON "Users"("Username");

CREATE TABLE IF NOT EXISTS "RefreshTokens" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "Token" VARCHAR(255) NOT NULL,
    "JwtId" VARCHAR(255) NOT NULL,
    "CreationDate" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "ExpiryDate" TIMESTAMPTZ NOT NULL,
    "Used" BOOLEAN NOT NULL DEFAULT FALSE,
    "Invalidated" BOOLEAN NOT NULL DEFAULT FALSE,
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE
);
CREATE INDEX IF NOT EXISTS "IX_RefreshTokens_UserId" ON "RefreshTokens"("UserId");
CREATE INDEX IF NOT EXISTS "IX_RefreshTokens_Token" ON "RefreshTokens"("Token");

CREATE TABLE IF NOT EXISTS "TodoList" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "Task" TEXT NOT NULL,
    "Subtitle" VARCHAR(255),
    "Tag" VARCHAR(50),
    "Urgent" BOOLEAN NOT NULL DEFAULT FALSE,
    "NotificationsEnabled" BOOLEAN NOT NULL DEFAULT FALSE,
    "NotificationTime" VARCHAR(5),
    "IsCompleted" BOOLEAN NOT NULL DEFAULT FALSE,
    "DueDate" TIMESTAMPTZ,
    "IsHabit" BOOLEAN NOT NULL DEFAULT FALSE,
    "Frequency" VARCHAR(50),
    "CustomDays" VARCHAR(255),
    "CurrentStreak" INT NOT NULL DEFAULT 0,
    "HighestStreak" INT NOT NULL DEFAULT 0,
    "LastCompletedAt" TIMESTAMPTZ,
    "PreviousCompletedAt" TIMESTAMPTZ,
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS "IX_TodoList_UserId" ON "TodoList"("UserId");

CREATE TABLE IF NOT EXISTS "Workouts" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "WorkoutType" TEXT NOT NULL,
    "Duration" INT, -- duración en minutos
    "CaloriesBurned" INT,
    "WorkoutDate" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS "IX_Workouts_UserId" ON "Workouts"("UserId");

CREATE TABLE IF NOT EXISTS "Diet" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "MealType" TEXT NOT NULL, -- desayuno, almuerzo, cena, etc.
    "Calories" INT,
    "MealDate" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS "IX_Diet_UserId" ON "Diet"("UserId");

CREATE TABLE IF NOT EXISTS "Categories" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID REFERENCES "Users"("Id") ON DELETE CASCADE,
    "Name" TEXT NOT NULL,
    "Description" TEXT,
    "MonthlyLimit" NUMERIC(10, 2),
    "Type" VARCHAR(20) NOT NULL DEFAULT 'Money',
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS "IX_Categories_UserId_Name" ON "Categories"("UserId", "Name");
CREATE INDEX IF NOT EXISTS "IX_Categories_Type" ON "Categories"("Type");

CREATE TABLE IF NOT EXISTS "Finances" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "TransactionType" TEXT NOT NULL, -- ingreso o gasto
    "Amount" NUMERIC(10, 2) NOT NULL,
    "Description" TEXT,
    "CategoryId" UUID REFERENCES "Categories"("Id") ON DELETE SET NULL,
    "PaymentMethod" TEXT NOT NULL DEFAULT '',
    "TransactionDate" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS "IX_Finances_CategoryId" ON "Finances"("CategoryId");
CREATE INDEX IF NOT EXISTS "IX_Finances_UserId" ON "Finances"("UserId");

CREATE TABLE IF NOT EXISTS "Notes" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "Type" VARCHAR(50) NOT NULL, -- 'idea' or 'diario'
    "Title" VARCHAR(255),
    "Content" TEXT,
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS "IX_Notes_UserId" ON "Notes"("UserId");

CREATE TABLE IF NOT EXISTS "ChecklistItems" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "NoteId" UUID NOT NULL REFERENCES "Notes"("Id") ON DELETE CASCADE,
    "Text" TEXT NOT NULL,
    "IsCompleted" BOOLEAN NOT NULL DEFAULT FALSE
);
CREATE INDEX IF NOT EXISTS "IX_ChecklistItems_NoteId" ON "ChecklistItems"("NoteId");

CREATE TABLE IF NOT EXISTS "Exercises" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "ExternalId" VARCHAR(255) NOT NULL,
    "Name" VARCHAR(255) NOT NULL,
    "BodyPart" VARCHAR(100),
    "Muscle" VARCHAR(100),
    "Equipment" VARCHAR(100),
    "Category" VARCHAR(100),
    "Instructions" TEXT,
    "GifS3Key" VARCHAR(500),
    "ThumbS3Key" VARCHAR(500)
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Exercises_ExternalId" ON "Exercises"("ExternalId");

CREATE TABLE IF NOT EXISTS "Routines" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "Name" VARCHAR(255) NOT NULL,
    "Description" TEXT,
    "DifficultyLevel" VARCHAR(50),
    "TargetDay" INTEGER NULL,
    "IsAiGenerated" BOOLEAN NOT NULL DEFAULT FALSE,
    "WarmupMinutes" INT NULL,
    "WarmupExercisesJson" TEXT NULL,
    "IncludeCardio" BOOLEAN NOT NULL DEFAULT FALSE,
    "CardioMinutes" INT NULL,
    "CardioType" TEXT NULL,
    "RoutineType" VARCHAR(32) NOT NULL DEFAULT 'Strength',
    "IsTemplate" BOOLEAN NOT NULL DEFAULT FALSE,
    "Purpose" TEXT NULL,
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS "IX_Routines_UserId" ON "Routines"("UserId");

CREATE TABLE IF NOT EXISTS "RoutineExercises" (
    "RoutineId" UUID NOT NULL REFERENCES "Routines"("Id") ON DELETE CASCADE,
    "ExerciseId" UUID NOT NULL REFERENCES "Exercises"("Id") ON DELETE CASCADE,
    "Sets" INT NOT NULL DEFAULT 1,
    "Reps" INT NOT NULL DEFAULT 1,
    "RestTimeInSeconds" INT NOT NULL DEFAULT 60,
    "Weight" DOUBLE PRECISION NOT NULL DEFAULT 0,
    CONSTRAINT "PK_RoutineExercises" PRIMARY KEY ("RoutineId", "ExerciseId")
);
CREATE INDEX IF NOT EXISTS "IX_RoutineExercises_ExerciseId" ON "RoutineExercises"("ExerciseId");

CREATE TABLE IF NOT EXISTS "WorkoutLogs" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "RoutineId" UUID NOT NULL REFERENCES "Routines"("Id") ON DELETE CASCADE,
    "DurationInSeconds" INT NOT NULL,
    "CompletedExercisesCount" INT NOT NULL,
    "DateCompleted" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS "IX_WorkoutLogs_RoutineId" ON "WorkoutLogs"("RoutineId");
CREATE INDEX IF NOT EXISTS "IX_WorkoutLogs_UserId" ON "WorkoutLogs"("UserId");

CREATE TABLE IF NOT EXISTS "DietTargets" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "TargetCalories" DOUBLE PRECISION NOT NULL,
    "ProteinGrams" DOUBLE PRECISION NOT NULL,
    "CarbsGrams" DOUBLE PRECISION NOT NULL,
    "FatGrams" DOUBLE PRECISION NOT NULL,
    "WaterTargetMl" DOUBLE PRECISION NOT NULL,
    "FastingProtocol" TEXT NOT NULL DEFAULT 'None',
    "EatingWindowStart" TEXT NOT NULL DEFAULT '12:00',
    "EatingWindowEnd" TEXT NOT NULL DEFAULT '20:00',
    "IsCalorieCyclingEnabled" BOOLEAN NOT NULL DEFAULT FALSE,
    "RestDayCarbMultiplier" DOUBLE PRECISION NOT NULL DEFAULT 0.0,
    "WorkoutDayCarbMultiplier" DOUBLE PRECISION NOT NULL DEFAULT 0.0,
    "FoodBudgetAmount" NUMERIC,
    "FoodBudgetCategoryId" UUID,
    "FoodBudgetCurrency" TEXT NOT NULL DEFAULT 'MXN',
    "FoodBudgetPeriod" TEXT NOT NULL DEFAULT 'Weekly',
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_DietTargets_UserId" ON "DietTargets"("UserId");

CREATE TABLE IF NOT EXISTS "Foods" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "Name" TEXT NOT NULL,
    "Brand" TEXT,
    "Barcode" TEXT,
    "Category" TEXT,
    "CategoryId" UUID REFERENCES "Categories"("Id") ON DELETE SET NULL,
    "ServingSize" DOUBLE PRECISION NOT NULL DEFAULT 100,
    "ServingUnit" TEXT NOT NULL DEFAULT 'g',
    "Calories" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Protein" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Carbs" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Fat" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Fiber" DOUBLE PRECISION,
    "SodiumMg" DOUBLE PRECISION,
    "PotassiumMg" DOUBLE PRECISION,
    "IsCustom" BOOLEAN NOT NULL DEFAULT FALSE,
    "UserId" UUID REFERENCES "Users"("Id"),
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS "IX_Foods_Barcode" ON "Foods"("Barcode");
CREATE INDEX IF NOT EXISTS "IX_Foods_Name" ON "Foods"("Name");
CREATE INDEX IF NOT EXISTS "IX_Foods_CategoryId" ON "Foods"("CategoryId");
CREATE INDEX IF NOT EXISTS "IX_Foods_UserId" ON "Foods"("UserId");

CREATE TABLE IF NOT EXISTS "Meals" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "Date" TEXT NOT NULL,
    "MealType" TEXT NOT NULL,
    "Name" TEXT NOT NULL,
    "Time" TEXT NOT NULL,
    "IsCompleted" BOOLEAN NOT NULL DEFAULT FALSE,
    "Calories" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Protein" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Carbs" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Fat" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS "IX_Meals_UserId_Date" ON "Meals"("UserId", "Date");

CREATE TABLE IF NOT EXISTS "MealItems" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "MealId" UUID NOT NULL REFERENCES "Meals"("Id") ON DELETE CASCADE,
    "FoodId" UUID REFERENCES "Foods"("Id"),
    "FoodName" TEXT NOT NULL,
    "Quantity" DOUBLE PRECISION NOT NULL,
    "Unit" TEXT NOT NULL DEFAULT 'g',
    "Calories" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Protein" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Carbs" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Fat" DOUBLE PRECISION NOT NULL DEFAULT 0
);
CREATE INDEX IF NOT EXISTS "IX_MealItems_FoodId" ON "MealItems"("FoodId");
CREATE INDEX IF NOT EXISTS "IX_MealItems_MealId" ON "MealItems"("MealId");

CREATE TABLE IF NOT EXISTS "WaterLogs" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "Date" TEXT NOT NULL,
    "ConsumedMl" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_WaterLogs_UserId_Date" ON "WaterLogs"("UserId", "Date");

CREATE TABLE IF NOT EXISTS "FastingLogs" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "StartTime" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "EndTime" TIMESTAMPTZ,
    "TargetHours" DOUBLE PRECISION NOT NULL DEFAULT 16,
    "FastingProtocol" TEXT NOT NULL DEFAULT '16:8',
    "IsActive" BOOLEAN NOT NULL DEFAULT TRUE,
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS "IX_FastingLogs_UserId_IsActive" ON "FastingLogs"("UserId", "IsActive");

CREATE TABLE IF NOT EXISTS "WorkoutSessions" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "RoutineId" UUID REFERENCES "Routines"("Id") ON DELETE SET NULL,
    "Name" TEXT NOT NULL DEFAULT 'Entrenamiento',
    "StartTime" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "EndTime" TIMESTAMPTZ,
    "DurationSeconds" INT NOT NULL DEFAULT 0,
    "TotalVolumeKg" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "TotalReps" INT NOT NULL DEFAULT 0,
    "CompletedSetsCount" INT NOT NULL DEFAULT 0,
    "XpEarned" INT NOT NULL DEFAULT 0,
    "IsActive" BOOLEAN NOT NULL DEFAULT TRUE,
    "Notes" TEXT
);
CREATE INDEX IF NOT EXISTS "IX_WorkoutSessions_RoutineId" ON "WorkoutSessions"("RoutineId");
CREATE INDEX IF NOT EXISTS "IX_WorkoutSessions_StartTime" ON "WorkoutSessions"("StartTime");
CREATE INDEX IF NOT EXISTS "IX_WorkoutSessions_UserId_IsActive" ON "WorkoutSessions"("UserId", "IsActive");

CREATE TABLE IF NOT EXISTS "WorkoutSets" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "WorkoutSessionId" UUID NOT NULL REFERENCES "WorkoutSessions"("Id") ON DELETE CASCADE,
    "ExerciseId" UUID NOT NULL REFERENCES "Exercises"("Id") ON DELETE RESTRICT,
    "SetOrder" INT NOT NULL DEFAULT 1,
    "Type" INT NOT NULL DEFAULT 0, -- 0: Normal, 1: Warmup, 2: DropSet, 3: Failure, 4: Timed
    "WeightKg" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Reps" INT NOT NULL DEFAULT 0,
    "Rpe" DOUBLE PRECISION,
    "DurationSeconds" INT,
    "CalculatedOneRepMax" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "IsCompleted" BOOLEAN NOT NULL DEFAULT FALSE,
    "CompletedAt" TIMESTAMPTZ
);
CREATE INDEX IF NOT EXISTS "IX_WorkoutSets_ExerciseId" ON "WorkoutSets"("ExerciseId");
CREATE INDEX IF NOT EXISTS "IX_WorkoutSets_ExerciseId_IsCompleted" ON "WorkoutSets"("ExerciseId", "IsCompleted");
CREATE INDEX IF NOT EXISTS "IX_WorkoutSets_WorkoutSessionId" ON "WorkoutSets"("WorkoutSessionId");

CREATE TABLE IF NOT EXISTS "UserGamifications" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "CurrentStreak" INT NOT NULL DEFAULT 0,
    "HighestStreak" INT NOT NULL DEFAULT 0,
    "LastActiveDate" TIMESTAMPTZ,
    "ScheduledRestDays" TEXT NOT NULL DEFAULT 'Saturday,Sunday',
    "StreakGracePeriodExpiresAt" TIMESTAMPTZ,
    "StreakFreezesAvailable" INT NOT NULL DEFAULT 2,
    "NxpTotal" INT NOT NULL DEFAULT 0,
    "Tier" TEXT NOT NULL DEFAULT 'Initiate',
    "Cyphers" INT NOT NULL DEFAULT 100,
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_UserGamifications_UserId" ON "UserGamifications"("UserId");

CREATE TABLE IF NOT EXISTS "Recipes" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID REFERENCES "Users"("Id") ON DELETE CASCADE,
    "ParentRecipeId" UUID REFERENCES "Recipes"("Id") ON DELETE SET NULL,
    "Name" TEXT NOT NULL,
    "Description" TEXT NOT NULL,
    "MealType" TEXT NOT NULL,
    "DietType" TEXT NOT NULL,
    "PrepTimeMinutes" INT NOT NULL DEFAULT 0,
    "CookTimeMinutes" INT NOT NULL DEFAULT 0,
    "Servings" INT NOT NULL DEFAULT 1,
    "TotalCalories" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "TotalProtein" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "TotalCarbs" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "TotalFat" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Difficulty" TEXT NOT NULL DEFAULT 'Easy',
    "IsCommunity" BOOLEAN NOT NULL DEFAULT FALSE,
    "Tags" TEXT NOT NULL DEFAULT '[]',
    "ImageUrl" TEXT,
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS "IX_Recipes_UserId" ON "Recipes"("UserId");
CREATE INDEX IF NOT EXISTS "IX_Recipes_MealType" ON "Recipes"("MealType");
CREATE INDEX IF NOT EXISTS "IX_Recipes_DietType" ON "Recipes"("DietType");
CREATE INDEX IF NOT EXISTS "IX_Recipes_IsCommunity" ON "Recipes"("IsCommunity");
CREATE INDEX IF NOT EXISTS "IX_Recipes_ParentRecipeId" ON "Recipes"("ParentRecipeId");

CREATE TABLE IF NOT EXISTS "RecipeIngredients" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "RecipeId" UUID NOT NULL REFERENCES "Recipes"("Id") ON DELETE CASCADE,
    "FoodId" UUID REFERENCES "Foods"("Id") ON DELETE SET NULL,
    "CustomFoodName" TEXT NOT NULL,
    "CookingState" TEXT NOT NULL DEFAULT 'Raw',
    "Quantity" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Unit" TEXT NOT NULL DEFAULT 'g',
    "Calories" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Protein" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Carbs" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Fat" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "IsOptional" BOOLEAN NOT NULL DEFAULT FALSE
);
CREATE INDEX IF NOT EXISTS "IX_RecipeIngredients_RecipeId" ON "RecipeIngredients"("RecipeId");
CREATE INDEX IF NOT EXISTS "IX_RecipeIngredients_FoodId" ON "RecipeIngredients"("FoodId");

CREATE TABLE IF NOT EXISTS "RecipeSteps" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "RecipeId" UUID NOT NULL REFERENCES "Recipes"("Id") ON DELETE CASCADE,
    "StepNumber" INT NOT NULL,
    "Instruction" TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS "IX_RecipeSteps_RecipeId_StepNumber" ON "RecipeSteps"("RecipeId", "StepNumber");

CREATE TABLE IF NOT EXISTS "PantryItems" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "FoodId" UUID REFERENCES "Foods"("Id") ON DELETE SET NULL,
    "Name" TEXT NOT NULL,
    "Quantity" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Unit" TEXT NOT NULL DEFAULT 'g',
    "Category" TEXT NOT NULL DEFAULT 'Other',
    "ExpirationDate" TIMESTAMPTZ,
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS "IX_PantryItems_UserId" ON "PantryItems"("UserId");
CREATE INDEX IF NOT EXISTS "IX_PantryItems_FoodId" ON "PantryItems"("FoodId");

CREATE TABLE IF NOT EXISTS "Habits" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "Name" TEXT NOT NULL,
    "Description" TEXT,
    "Icon" TEXT NOT NULL,
    "Color" TEXT NOT NULL,
    "Category" TEXT NOT NULL,
    "HabitType" TEXT NOT NULL, -- 'Build' o 'Quit'
    "TrackingType" TEXT NOT NULL, -- 'YesNo', 'Numeric', 'Timer'
    "TargetValue" DOUBLE PRECISION NOT NULL DEFAULT 1,
    "TargetUnit" TEXT,
    "OnTapAction" TEXT NOT NULL DEFAULT 'ToggleOrAddOne',
    "FrequencyType" TEXT NOT NULL DEFAULT 'Daily', -- 'Daily', 'SpecificDays', 'TimesPerPeriod', 'RepeatInterval'
    "FrequencyDays" TEXT,
    "FrequencyTargetCount" INT NOT NULL DEFAULT 1,
    "EveryNDaysInterval" INT NOT NULL DEFAULT 1,
    "StreakUnit" TEXT NOT NULL DEFAULT 'Days',
    "StreakGoal" INT,
    "FillMetPeriods" BOOLEAN NOT NULL DEFAULT FALSE,
    "AutoCompleteSource" TEXT, -- ej. 'WaterLog', 'WorkoutSession', 'Diet'
    "CurrentStreak" INT NOT NULL DEFAULT 0,
    "BestStreak" INT NOT NULL DEFAULT 0,
    "LastCompletedDate" TIMESTAMPTZ,
    "IsArchived" BOOLEAN NOT NULL DEFAULT FALSE,
    "OrderIndex" INT NOT NULL DEFAULT 0,
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS "IX_Habits_UserId_IsArchived" ON "Habits"("UserId", "IsArchived");
CREATE INDEX IF NOT EXISTS "IX_Habits_AutoCompleteSource" ON "Habits"("AutoCompleteSource");

CREATE TABLE IF NOT EXISTS "HabitCompletions" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "HabitId" UUID NOT NULL REFERENCES "Habits"("Id") ON DELETE CASCADE,
    "UserId" UUID NOT NULL REFERENCES "Users"("Id") ON DELETE CASCADE,
    "Date" TEXT NOT NULL, -- 'yyyy-MM-dd'
    "Amount" DOUBLE PRECISION NOT NULL DEFAULT 0,
    "Status" TEXT NOT NULL DEFAULT 'Completed', -- 'Completed', 'Partial', 'Slip', 'Skipped'
    "Note" TEXT,
    "LoggedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    "CreatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_HabitCompletions_HabitId_Date" ON "HabitCompletions"("HabitId", "Date");
CREATE INDEX IF NOT EXISTS "IX_HabitCompletions_UserId_Date" ON "HabitCompletions"("UserId", "Date");

CREATE TABLE IF NOT EXISTS "HabitReminders" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "HabitId" UUID NOT NULL REFERENCES "Habits"("Id") ON DELETE CASCADE,
    "Time" TEXT NOT NULL, -- 'HH:mm'
    "DaysOfWeek" TEXT,
    "IsEnabled" BOOLEAN NOT NULL DEFAULT TRUE
);
CREATE INDEX IF NOT EXISTS "IX_HabitReminders_HabitId" ON "HabitReminders"("HabitId");

CREATE TABLE IF NOT EXISTS "CardioSessions" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "UserId" UUID NOT NULL,
    "Name" TEXT NOT NULL,
    "Environment" TEXT NOT NULL,
    "ActivityType" TEXT NOT NULL,
    "TrackingMode" TEXT NOT NULL,
    "StartTime" TIMESTAMPTZ NOT NULL,
    "EndTime" TIMESTAMPTZ,
    "TotalDurationSeconds" INT NOT NULL,
    "DistanceKm" DOUBLE PRECISION,
    "EstimatedCalories" DOUBLE PRECISION NOT NULL,
    "IsAiGenerated" BOOLEAN NOT NULL DEFAULT FALSE,
    "Notes" TEXT
);
CREATE INDEX IF NOT EXISTS "IX_CardioSessions_UserId_StartTime" ON "CardioSessions"("UserId", "StartTime");

CREATE TABLE IF NOT EXISTS "CardioSegments" (
    "Id" UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    "CardioSessionId" UUID NOT NULL REFERENCES "CardioSessions"("Id") ON DELETE CASCADE,
    "SegmentOrder" INT NOT NULL,
    "State" TEXT NOT NULL,
    "DurationSeconds" INT NOT NULL,
    "StartedAt" TIMESTAMPTZ NOT NULL,
    "EndedAt" TIMESTAMPTZ NOT NULL
);
CREATE INDEX IF NOT EXISTS "IX_CardioSegments_CardioSessionId" ON "CardioSegments"("CardioSessionId");

-- Sincronización con Entity Framework Core (permite iniciar el backend con MigrateAsync() sin colisiones)
CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" VARCHAR(150) NOT NULL,
    "ProductVersion" VARCHAR(32) NOT NULL,
    CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId")
);

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES
    ('20260913055824_InitialCreateWithUUID', '10.0.16'),
    ('20260914033903_AddCategoryEntity', '10.0.16'),
    ('20260915021556_AddMonthlyLimitToCategory', '10.0.16'),
    ('20260917003754_AddHabitTrackingToTodoList', '10.0.16'),
    ('20260917061919_AddSubtitleTagUrgentToTodoList', '10.0.16'),
    ('20260918054001_AddPaymentMethodToFinance', '10.0.16'),
    ('20260921055218_AddDescriptionToFinance', '10.0.16'),
    ('20260921072234_AddPreviousCompletedAt', '10.0.16'),
    ('20260926025123_AddNotificationsEnabled', '10.0.16'),
    ('20260926053912_AddNotesModule', '10.0.16'),
    ('20261002001427_AddNotificationTime', '10.0.16'),
    ('20261004194456_AddRoutinesAndExercises', '10.0.16'),
    ('20261007063233_SyncDB', '10.0.16'),
    ('20261007073346_AddWeightToRoutineExercise', '10.0.16'),
    ('20261023073748_AddDietModule', '10.0.16'),
    ('20261024074603_AddDietaToUser', '10.0.16'),
    ('20261106053858_AddWorkoutSessionsAndSets', '10.0.16'),
    ('20261107021952_AddUserGamification', '10.0.16'),
    ('20261110070408_AddFoodCategoryAndTypeToCategories', '10.0.16'),
    ('20261110225449_AddRecipesAndPantryAndCycling', '10.0.16'),
    ('20261116054129_AddHabitsAndCompletions', '10.0.16'),
    ('20261124084835_AddIsAiGeneratedToRoutine', '10.0.16'),
    ('20261125055800_AddRoadmapFeatures', '10.0.16'),
    ('20261217183919_AddPerformanceIndexes', '10.0.16'),
    ('20261226092136_EnsureSyncDbSchema', '10.0.16')
ON CONFLICT ("MigrationId") DO NOTHING;
