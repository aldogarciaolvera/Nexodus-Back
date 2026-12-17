using System.Globalization;
using FluentValidation;
using Nexodus_Back.Application.DTOs.Diet;

namespace Nexodus_Back.Application.Validators;

public class AddWaterDtoValidator : AbstractValidator<AddWaterDto>
{
    public AddWaterDtoValidator()
    {
        RuleFor(x => x.Date)
            .NotEmpty().WithMessage("La fecha es requerida.")
            .Must(d => DateOnly.TryParseExact(d?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            .WithMessage("El formato de fecha debe ser YYYY-MM-DD válido.");

        RuleFor(x => x.AmountMl)
            .GreaterThan(0).WithMessage("La cantidad de agua debe ser mayor a 0 ml.")
            .LessThanOrEqualTo(10000).WithMessage("La cantidad de agua no puede exceder 10,000 ml por registro.");
    }
}

public class SetWaterDtoValidator : AbstractValidator<SetWaterDto>
{
    public SetWaterDtoValidator()
    {
        RuleFor(x => x.Date)
            .NotEmpty().WithMessage("La fecha es requerida.")
            .Must(d => DateOnly.TryParseExact(d?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            .WithMessage("El formato de fecha debe ser YYYY-MM-DD válido.");

        RuleFor(x => x.TotalMl)
            .InclusiveBetween(0, 20000).WithMessage("El total de agua debe estar entre 0 y 20,000 ml.");
    }
}

public class StartFastingDtoValidator : AbstractValidator<StartFastingDto>
{
    public StartFastingDtoValidator()
    {
        RuleFor(x => x.TargetHours)
            .InclusiveBetween(1, 72)
            .WithMessage("Las horas de ayuno deben ser entre 1 y 72 horas.");

        RuleFor(x => x.FastingProtocol)
            .MaximumLength(30).When(x => !string.IsNullOrEmpty(x.FastingProtocol))
            .WithMessage("El protocolo de ayuno no puede exceder 30 caracteres.");
    }
}
