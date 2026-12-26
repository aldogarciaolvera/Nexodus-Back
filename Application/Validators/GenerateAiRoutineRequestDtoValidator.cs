using FluentValidation;
using Nexodus_Back.Application.DTOs;

namespace Nexodus_Back.Application.Validators;

public class GenerateAiRoutineRequestDtoValidator : AbstractValidator<GenerateAiRoutineRequestDto>
{
    public GenerateAiRoutineRequestDtoValidator()
    {
        RuleFor(x => x)
            .Must(x => !string.IsNullOrWhiteSpace(x.Prompt) || !string.IsNullOrWhiteSpace(x.RoutineName))
            .WithMessage("Debes indicar qué deseas entrenar o proporcionar un nombre para la rutina.");

        RuleFor(x => x.Prompt)
            .MaximumLength(500)
            .When(x => !string.IsNullOrWhiteSpace(x.Prompt))
            .WithMessage("La descripción de lo que quieres entrenar no puede superar los 500 caracteres.");

        RuleFor(x => x.RoutineName)
            .MaximumLength(100)
            .When(x => !string.IsNullOrWhiteSpace(x.RoutineName))
            .WithMessage("El nombre de la rutina no puede superar los 100 caracteres.");

        RuleFor(x => x.DurationMinutes)
            .InclusiveBetween(5, 60)
            .When(x => string.Equals(x.RoutineType, "Stretching", StringComparison.OrdinalIgnoreCase))
            .WithMessage("La duración de estiramiento debe estar entre 5 y 60 minutos.");

        RuleFor(x => x.DurationMinutes)
            .InclusiveBetween(15, 180)
            .When(x => !string.Equals(x.RoutineType, "Stretching", StringComparison.OrdinalIgnoreCase))
            .WithMessage("La duración objetivo debe estar entre 15 y 180 minutos.");

        RuleFor(x => x.Goal)
            .MaximumLength(50).WithMessage("El objetivo no puede exceder 50 caracteres.");

        RuleFor(x => x.DifficultyLevel)
            .MaximumLength(50).WithMessage("El nivel de dificultad no puede exceder 50 caracteres.");

        RuleFor(x => x.RoutineType)
            .MaximumLength(32).WithMessage("El tipo de rutina no puede exceder 32 caracteres.");

        RuleFor(x => x.CardioType)
            .MaximumLength(100).When(x => !string.IsNullOrEmpty(x.CardioType))
            .WithMessage("El tipo de cardio no puede exceder 100 caracteres.");

        RuleFor(x => x.UserWeightKg)
            .InclusiveBetween(20, 300).When(x => x.UserWeightKg.HasValue)
            .WithMessage("El peso debe estar entre 20 y 300 kg.");

        RuleFor(x => x.UserHeightM)
            .InclusiveBetween(1.0, 2.5).When(x => x.UserHeightM.HasValue)
            .WithMessage("La estatura debe estar entre 1.0 y 2.5 m.");

        RuleFor(x => x.WarmupMinutes)
            .InclusiveBetween(1, 60).When(x => x.WarmupMinutes.HasValue)
            .WithMessage("El calentamiento debe estar entre 1 y 60 minutos.");

        RuleFor(x => x.CardioMinutes)
            .InclusiveBetween(1, 120).When(x => x.CardioMinutes.HasValue)
            .WithMessage("Los minutos de cardio deben estar entre 1 y 120.");
    }
}

/// <summary>
/// Validator for swapping an exercise in an AI-generated routine.
/// </summary>
public class SwapAiExerciseRequestDtoValidator : AbstractValidator<SwapAiExerciseRequestDto>
{
    public SwapAiExerciseRequestDtoValidator()
    {
        RuleFor(x => x.ExerciseIdToReplace)
            .NotEmpty().WithMessage("El ID del ejercicio a reemplazar es obligatorio.");

        RuleFor(x => x.CurrentRoutineExerciseIds)
            .NotNull().WithMessage("La lista de ejercicios actuales es obligatoria.");

        RuleFor(x => x.Goal)
            .MaximumLength(50).WithMessage("El objetivo no puede exceder 50 caracteres.");

        RuleFor(x => x.DifficultyLevel)
            .MaximumLength(50).WithMessage("El nivel de dificultad no puede exceder 50 caracteres.");

        RuleFor(x => x.RoutineName)
            .MaximumLength(100).When(x => !string.IsNullOrEmpty(x.RoutineName))
            .WithMessage("El nombre de la rutina no puede exceder 100 caracteres.");

        RuleFor(x => x.RoutineType)
            .MaximumLength(32).WithMessage("El tipo de rutina no puede exceder 32 caracteres.")
            .Must(t => string.IsNullOrWhiteSpace(t) ||
                       t.Equals("Strength", StringComparison.OrdinalIgnoreCase) ||
                       t.Equals("Stretching", StringComparison.OrdinalIgnoreCase))
            .WithMessage("El tipo de rutina debe ser 'Strength' o 'Stretching'.");

        RuleFor(x => x.Reason)
            .MaximumLength(32).WithMessage("El motivo de cambio no puede exceder 32 caracteres.")
            .Must(r => string.IsNullOrWhiteSpace(r) ||
                       r.Equals("NoEquipment", StringComparison.OrdinalIgnoreCase) ||
                       r.Equals("Preference", StringComparison.OrdinalIgnoreCase))
            .WithMessage("El motivo debe ser 'NoEquipment' o 'Preference'.");
    }
}
