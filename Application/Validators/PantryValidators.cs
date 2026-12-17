using System.Collections.Generic;
using FluentValidation;
using Nexodus_Back.Application.DTOs.Diet;

namespace Nexodus_Back.Application.Validators;

public class CreatePantryItemDtoValidator : AbstractValidator<CreatePantryItemDto>
{
    public CreatePantryItemDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre del ingrediente es obligatorio.")
            .MaximumLength(150).WithMessage("El nombre no puede exceder 150 caracteres.");

        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("La cantidad debe ser mayor a 0.")
            .LessThanOrEqualTo(100000).WithMessage("La cantidad no puede exceder 100,000.");

        RuleFor(x => x.Unit)
            .NotEmpty().WithMessage("La unidad de medida es obligatoria.")
            .MaximumLength(20).WithMessage("La unidad no puede exceder 20 caracteres.");

        RuleFor(x => x.Category)
            .MaximumLength(60).When(x => !string.IsNullOrEmpty(x.Category))
            .WithMessage("La categoría no puede exceder 60 caracteres.");
    }
}

public class BulkCreatePantryItemsValidator : AbstractValidator<List<CreatePantryItemDto>>
{
    public BulkCreatePantryItemsValidator()
    {
        RuleFor(x => x)
            .NotEmpty().WithMessage("Debe enviar al menos un ingrediente.")
            .Must(x => x.Count <= 100).WithMessage("No se pueden agregar más de 100 ingredientes en un solo lote.");

        RuleForEach(x => x).SetValidator(new CreatePantryItemDtoValidator());
    }
}

public class UpdatePantryItemDtoValidator : AbstractValidator<UpdatePantryItemDto>
{
    public UpdatePantryItemDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre no puede estar vacío.")
            .MaximumLength(150).WithMessage("El nombre no puede exceder 150 caracteres.")
            .When(x => x.Name != null);

        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("La cantidad debe ser mayor a 0.")
            .LessThanOrEqualTo(100000).WithMessage("La cantidad no puede exceder 100,000.")
            .When(x => x.Quantity.HasValue);

        RuleFor(x => x.Unit)
            .NotEmpty().WithMessage("La unidad de medida no puede estar vacía.")
            .MaximumLength(20).WithMessage("La unidad no puede exceder 20 caracteres.")
            .When(x => x.Unit != null);

        RuleFor(x => x.Category)
            .MaximumLength(60).When(x => !string.IsNullOrEmpty(x.Category))
            .WithMessage("La categoría no puede exceder 60 caracteres.");
    }
}

