using System.Globalization;
using FluentValidation;
using Nexodus_Back.Application.DTOs.Diet;

namespace Nexodus_Back.Application.Validators;

public class CreateMealItemDtoValidator : AbstractValidator<CreateMealItemDto>
{
    public CreateMealItemDtoValidator()
    {
        RuleFor(x => x.FoodName)
            .NotEmpty().WithMessage("El nombre del alimento es obligatorio.")
            .MaximumLength(150).WithMessage("El nombre del alimento no puede exceder 150 caracteres.");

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

public class CreateMealDtoValidator : AbstractValidator<CreateMealDto>
{
    public CreateMealDtoValidator()
    {
        RuleFor(x => x.Date)
            .NotEmpty().WithMessage("La fecha es requerida.")
            .Must(d => DateOnly.TryParseExact(d?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            .WithMessage("El formato de fecha debe ser YYYY-MM-DD válido.");

        RuleFor(x => x.MealType)
            .NotEmpty().WithMessage("El tipo de comida es requerido.")
            .MaximumLength(30).WithMessage("El tipo de comida no puede exceder 30 caracteres.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre de la comida es requerido.")
            .MaximumLength(100).WithMessage("El nombre de la comida no debe exceder 100 caracteres.");

        RuleFor(x => x.Calories).GreaterThanOrEqualTo(0).WithMessage("Las calorías no pueden ser negativas.");
        RuleFor(x => x.Protein).GreaterThanOrEqualTo(0).WithMessage("La proteína no puede ser negativa.");
        RuleFor(x => x.Carbs).GreaterThanOrEqualTo(0).WithMessage("Los carbohidratos no pueden ser negativos.");
        RuleFor(x => x.Fat).GreaterThanOrEqualTo(0).WithMessage("Las grasas no pueden ser negativas.");

        RuleForEach(x => x.Items).SetValidator(new CreateMealItemDtoValidator());
    }
}

public class UpdateMealDtoValidator : AbstractValidator<UpdateMealDto>
{
    public UpdateMealDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre de la comida no puede estar vacío.")
            .MaximumLength(100).WithMessage("El nombre de la comida no debe exceder 100 caracteres.")
            .When(x => x.Name != null);

        RuleFor(x => x.MealType)
            .NotEmpty().WithMessage("El tipo de comida no puede estar vacío.")
            .MaximumLength(30).WithMessage("El tipo de comida no puede exceder 30 caracteres.")
            .When(x => x.MealType != null);

        RuleFor(x => x.Calories).GreaterThanOrEqualTo(0).When(x => x.Calories.HasValue).WithMessage("Las calorías no pueden ser negativas.");
        RuleFor(x => x.Protein).GreaterThanOrEqualTo(0).When(x => x.Protein.HasValue).WithMessage("La proteína no puede ser negativa.");
        RuleFor(x => x.Carbs).GreaterThanOrEqualTo(0).When(x => x.Carbs.HasValue).WithMessage("Los carbohidratos no pueden ser negativos.");
        RuleFor(x => x.Fat).GreaterThanOrEqualTo(0).When(x => x.Fat.HasValue).WithMessage("Las grasas no pueden ser negativas.");

        RuleForEach(x => x.Items).SetValidator(new CreateMealItemDtoValidator())
            .When(x => x.Items != null);
    }
}
