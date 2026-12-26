using FluentValidation;
using Nexodus_Back.Application.DTOs.Diet;

namespace Nexodus_Back.Application.Validators;

public class CreateFoodItemDtoValidator : AbstractValidator<CreateFoodItemDto>
{
    public CreateFoodItemDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre del alimento es requerido.")
            .MaximumLength(150).WithMessage("El nombre no puede exceder 150 caracteres.");

        RuleFor(x => x.Brand)
            .MaximumLength(100).When(x => !string.IsNullOrEmpty(x.Brand))
            .WithMessage("La marca no puede exceder 100 caracteres.");

        RuleFor(x => x.Barcode)
            .Matches(@"^[0-9A-Za-z-]{4,32}$").When(x => !string.IsNullOrWhiteSpace(x.Barcode))
            .WithMessage("El código de barras debe contener entre 4 y 32 caracteres alfanuméricos o guiones.");

        RuleFor(x => x.Category)
            .MaximumLength(60).When(x => !string.IsNullOrEmpty(x.Category))
            .WithMessage("La categoría no puede exceder 60 caracteres.");

        RuleFor(x => x.ServingSize)
            .GreaterThan(0).WithMessage("La porción debe ser mayor a 0.")
            .LessThanOrEqualTo(10000).WithMessage("La porción no puede exceder 10,000.");

        RuleFor(x => x.ServingUnit)
            .NotEmpty().WithMessage("La unidad de medida es requerida.")
            .MaximumLength(20).WithMessage("La unidad no puede exceder 20 caracteres.");

        RuleFor(x => x.Calories).GreaterThanOrEqualTo(0).WithMessage("Las calorías no pueden ser negativas.");
        RuleFor(x => x.Protein).GreaterThanOrEqualTo(0).WithMessage("La proteína no puede ser negativa.");
        RuleFor(x => x.Carbs).GreaterThanOrEqualTo(0).WithMessage("Los carbohidratos no pueden ser negativos.");
        RuleFor(x => x.Fat).GreaterThanOrEqualTo(0).WithMessage("Las grasas no pueden ser negativas.");
        RuleFor(x => x.Fiber).GreaterThanOrEqualTo(0).When(x => x.Fiber.HasValue).WithMessage("La fibra no puede ser negativa.");
        RuleFor(x => x.SodiumMg).GreaterThanOrEqualTo(0).When(x => x.SodiumMg.HasValue).WithMessage("El sodio no puede ser negativo.");
        RuleFor(x => x.PotassiumMg).GreaterThanOrEqualTo(0).When(x => x.PotassiumMg.HasValue).WithMessage("El potasio no puede ser negativo.");
    }
}
