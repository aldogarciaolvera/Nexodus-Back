using FluentValidation;
using Nexodus_Back.Application.DTOs;

namespace Nexodus_Back.Application.Validators;

public class StartWorkoutSessionDtoValidator : AbstractValidator<StartWorkoutSessionDto>
{
    public StartWorkoutSessionDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().When(x => x.Name != null).WithMessage("El nombre de la sesión no puede estar vacío.")
            .MaximumLength(100).WithMessage("El nombre de la sesión no puede exceder 100 caracteres.");

        When(x => x.RoutineId.HasValue, () =>
        {
            RuleFor(x => x.RoutineId!.Value)
                .NotEmpty().WithMessage("El ID de la rutina no puede ser un GUID vacío.");
        });
    }
}

public class LogWorkoutSetDtoValidator : AbstractValidator<LogWorkoutSetDto>
{
    public LogWorkoutSetDtoValidator()
    {
        RuleFor(x => x.ExerciseId)
            .NotEmpty().WithMessage("El ID del ejercicio es obligatorio.");

        RuleFor(x => x.SetOrder)
            .InclusiveBetween(1, 100).WithMessage("El orden de la serie debe estar entre 1 y 100.");

        RuleFor(x => x.Type)
            .IsInEnum().WithMessage("El tipo de serie no es válido.");

        RuleFor(x => x.WeightKg)
            .InclusiveBetween(0, 1000).WithMessage("El peso en kg debe estar entre 0 y 1000.");

        RuleFor(x => x.Reps)
            .InclusiveBetween(0, 500).WithMessage("Las repeticiones deben estar entre 0 y 500.");

        When(x => x.Rpe.HasValue, () =>
        {
            RuleFor(x => x.Rpe!.Value)
                .InclusiveBetween(1, 10).WithMessage("El RPE debe estar comprendido entre 1 y 10.");
        });

        When(x => x.DurationSeconds.HasValue, () =>
        {
            RuleFor(x => x.DurationSeconds!.Value)
                .InclusiveBetween(0, 86400).WithMessage("La duración en segundos debe estar entre 0 y 86,400.");
        });
    }
}

public class FinishWorkoutSessionDtoValidator : AbstractValidator<FinishWorkoutSessionDto>
{
    public FinishWorkoutSessionDtoValidator()
    {
        When(x => !string.IsNullOrEmpty(x.Notes), () =>
        {
            RuleFor(x => x.Notes)
                .MaximumLength(500).WithMessage("Las notas no pueden exceder 500 caracteres.");
        });
    }
}
