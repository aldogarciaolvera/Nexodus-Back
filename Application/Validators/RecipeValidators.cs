using System;
using System.Globalization;
using FluentValidation;
using Nexodus_Back.Application.DTOs.Diet;

namespace Nexodus_Back.Application.Validators;

public class CreateRecipeIngredientDtoValidator : AbstractValidator<CreateRecipeIngredientDto>
{
    public CreateRecipeIngredientDtoValidator()
    {
        RuleFor(x => x.CustomFoodName)
            .NotEmpty().WithMessage("El nombre del ingrediente es obligatorio.")
            .MaximumLength(150).WithMessage("El nombre del ingrediente no puede exceder 150 caracteres.");

        RuleFor(x => x.CookingState)
            .MaximumLength(50).WithMessage("El estado de cocción no puede exceder 50 caracteres.");

        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("La cantidad debe ser mayor a 0.")
            .LessThanOrEqualTo(100000).WithMessage("La cantidad no puede exceder 100,000.");

        RuleFor(x => x.Unit)
            .NotEmpty().WithMessage("La unidad es obligatoria.")
            .MaximumLength(20).WithMessage("La unidad no puede exceder 20 caracteres.");

        RuleFor(x => x.Calories).GreaterThanOrEqualTo(0).WithMessage("Las calorías no pueden ser negativas.");
        RuleFor(x => x.Protein).GreaterThanOrEqualTo(0).WithMessage("La proteína no puede ser negativa.");
        RuleFor(x => x.Carbs).GreaterThanOrEqualTo(0).WithMessage("Los carbohidratos no pueden ser negativos.");
        RuleFor(x => x.Fat).GreaterThanOrEqualTo(0).WithMessage("Las grasas no pueden ser negativas.");
    }
}

public class CreateRecipeStepDtoValidator : AbstractValidator<CreateRecipeStepDto>
{
    public CreateRecipeStepDtoValidator()
    {
        RuleFor(x => x.Instruction)
            .NotEmpty().WithMessage("La instrucción del paso es obligatoria.")
            .MaximumLength(1000).WithMessage("La instrucción del paso no puede exceder 1000 caracteres.");
    }
}

public class CreateRecipeDtoValidator : AbstractValidator<CreateRecipeDto>
{
    public CreateRecipeDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre de la receta es obligatorio.")
            .MaximumLength(150).WithMessage("El nombre no puede exceder 150 caracteres.");

        RuleFor(x => x.Description)
            .MaximumLength(1000).When(x => !string.IsNullOrEmpty(x.Description))
            .WithMessage("La descripción no puede exceder 1000 caracteres.");

        RuleFor(x => x.Servings)
            .InclusiveBetween(1, 100).WithMessage("Las porciones deben estar entre 1 y 100.");

        RuleFor(x => x.PrepTimeMinutes)
            .InclusiveBetween(0, 1440).WithMessage("El tiempo de preparación debe estar entre 0 y 1440 minutos.");

        RuleFor(x => x.CookTimeMinutes)
            .InclusiveBetween(0, 1440).WithMessage("El tiempo de cocción debe estar entre 0 y 1440 minutos.");

        RuleFor(x => x.ImageUrl)
            .MaximumLength(2048)
            .Must(BeValidHttpUrl).When(x => !string.IsNullOrWhiteSpace(x.ImageUrl))
            .WithMessage("La URL de imagen debe usar HTTP o HTTPS válido.");

        RuleForEach(x => x.Ingredients).SetValidator(new CreateRecipeIngredientDtoValidator());
        RuleForEach(x => x.Steps).SetValidator(new CreateRecipeStepDtoValidator());
    }

    internal static bool BeValidHttpUrl(string? url) =>
        Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}

public class UpdateRecipeDtoValidator : AbstractValidator<UpdateRecipeDto>
{
    public UpdateRecipeDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre no puede estar vacío.")
            .MaximumLength(150).WithMessage("El nombre no puede exceder 150 caracteres.")
            .When(x => x.Name != null);

        RuleFor(x => x.Description)
            .MaximumLength(1000).When(x => !string.IsNullOrEmpty(x.Description))
            .WithMessage("La descripción no puede exceder 1000 caracteres.");

        RuleFor(x => x.Servings)
            .InclusiveBetween(1, 100).WithMessage("Las porciones deben estar entre 1 y 100.")
            .When(x => x.Servings.HasValue);

        RuleFor(x => x.PrepTimeMinutes)
            .InclusiveBetween(0, 1440).WithMessage("El tiempo de preparación debe estar entre 0 y 1440 minutos.")
            .When(x => x.PrepTimeMinutes.HasValue);

        RuleFor(x => x.CookTimeMinutes)
            .InclusiveBetween(0, 1440).WithMessage("El tiempo de cocción debe estar entre 0 y 1440 minutos.")
            .When(x => x.CookTimeMinutes.HasValue);

        RuleFor(x => x.ImageUrl)
            .MaximumLength(2048)
            .Must(CreateRecipeDtoValidator.BeValidHttpUrl).When(x => !string.IsNullOrWhiteSpace(x.ImageUrl))
            .WithMessage("La URL de imagen debe usar HTTP o HTTPS válido.");

        RuleForEach(x => x.Ingredients).SetValidator(new CreateRecipeIngredientDtoValidator())
            .When(x => x.Ingredients != null);
        RuleForEach(x => x.Steps).SetValidator(new CreateRecipeStepDtoValidator())
            .When(x => x.Steps != null);
    }
}

public class LogRecipeAsMealDtoValidator : AbstractValidator<LogRecipeAsMealDto>
{
    public LogRecipeAsMealDtoValidator()
    {
        RuleFor(x => x.RecipeId)
            .NotEmpty().WithMessage("El ID de la receta es obligatorio.");

        RuleFor(x => x.Date)
            .NotEmpty().WithMessage("La fecha del registro es obligatoria.")
            .Must(d => DateOnly.TryParseExact(d?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            .WithMessage("El formato de fecha debe ser YYYY-MM-DD válido.");

        RuleFor(x => x.MealType)
            .NotEmpty().WithMessage("El tipo de comida es obligatorio.")
            .MaximumLength(30).WithMessage("El tipo de comida no puede exceder 30 caracteres.");

        RuleFor(x => x.Servings)
            .InclusiveBetween(0.1, 100).WithMessage("Las porciones deben estar entre 0.1 y 100.");

        RuleFor(x => x.FallbackRecipe!)
            .SetValidator(new CreateRecipeDtoValidator())
            .When(x => x.FallbackRecipe != null);
    }
}

public class MatchMacrosRecipeRequestDtoValidator : AbstractValidator<MatchMacrosRecipeRequestDto>
{
    public MatchMacrosRecipeRequestDtoValidator()
    {
        RuleFor(x => x.RemainingCalories)
            .InclusiveBetween(0, 15000).WithMessage("Las calorías restantes deben estar entre 0 y 15,000.");

        RuleFor(x => x.RemainingProtein)
            .InclusiveBetween(0, 1000).WithMessage("Las proteínas restantes deben estar entre 0 y 1,000 g.");

        RuleFor(x => x.RemainingCarbs)
            .InclusiveBetween(0, 2000).WithMessage("Los carbohidratos restantes deben estar entre 0 y 2,000 g.");

        RuleFor(x => x.RemainingFat)
            .InclusiveBetween(0, 1000).WithMessage("Las grasas restantes deben estar entre 0 y 1,000 g.");

        RuleFor(x => x.Preferences)
            .MaximumLength(500).When(x => !string.IsNullOrEmpty(x.Preferences))
            .WithMessage("Las preferencias no pueden superar los 500 caracteres.");

        RuleFor(x => x.MaxBudgetPerMeal)
            .GreaterThan(0).When(x => x.MaxBudgetPerMeal.HasValue)
            .WithMessage("El presupuesto máximo por comida debe ser mayor a 0.");

        RuleFor(x => x.MaxPrepTimeMinutes)
            .InclusiveBetween(1, 180).WithMessage("El tiempo de preparación debe estar entre 1 y 180 minutos.");
    }
}

public class PantryCookRequestDtoValidator : AbstractValidator<PantryCookRequestDto>
{
    public PantryCookRequestDtoValidator()
    {
        RuleFor(x => x.FreeTextIngredients)
            .MaximumLength(500).When(x => !string.IsNullOrEmpty(x.FreeTextIngredients))
            .WithMessage("Los ingredientes en texto libre no pueden superar los 500 caracteres.");

        RuleFor(x => x.Ingredients)
            .Must(list => list == null || list.Count <= 50)
            .WithMessage("No puedes enviar más de 50 ingredientes.");

        RuleFor(x => x.MaxPrepTimeMinutes)
            .InclusiveBetween(1, 180).WithMessage("El tiempo de preparación debe estar entre 1 y 180 minutos.");
    }
}

