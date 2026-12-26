using System.Linq;
using FluentValidation;
using Nexodus_Back.Application.DTOs;

namespace Nexodus_Back.Application.Validators;

public class CreateRoutineDtoValidator : AbstractValidator<CreateRoutineDto>
{
    public CreateRoutineDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre de la rutina es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre de la rutina no puede superar los 100 caracteres.");

        RuleFor(x => x.Description)
            .MaximumLength(500).When(x => !string.IsNullOrEmpty(x.Description))
            .WithMessage("La descripción no puede superar los 500 caracteres.");

        RuleFor(x => x.TargetDay)
            .InclusiveBetween(1, 7).When(x => x.TargetDay.HasValue)
            .WithMessage("El día objetivo debe estar entre 1 (Lunes) y 7 (Domingo).");

        RuleFor(x => x.WarmupMinutes)
            .InclusiveBetween(1, 60).When(x => x.WarmupMinutes.HasValue)
            .WithMessage("El calentamiento debe estar entre 1 y 60 minutos.");

        RuleFor(x => x.CardioMinutes)
            .InclusiveBetween(1, 180).When(x => x.CardioMinutes.HasValue)
            .WithMessage("Los minutos de cardio deben estar entre 1 y 180.");

        RuleFor(x => x.Exercises)
            .Must(list =>
            {
                if (list == null) return true;
                var items = list.ToList();
                return items.Select(e => e.ExerciseId).Distinct().Count() == items.Count;
            })
            .WithMessage("No se permiten ejercicios duplicados en la misma rutina.");

        RuleForEach(x => x.Exercises).SetValidator(new CreateRoutineExerciseDtoValidator());
    }
}

public class CreateRoutineExerciseDtoValidator : AbstractValidator<CreateRoutineExerciseDto>
{
    public CreateRoutineExerciseDtoValidator()
    {
        RuleFor(x => x.ExerciseId)
            .NotEmpty().WithMessage("El ID del ejercicio es obligatorio.");

        RuleFor(x => x.Sets)
            .InclusiveBetween(1, 50).WithMessage("Las series deben estar entre 1 y 50.");

        RuleFor(x => x.Reps)
            .InclusiveBetween(1, 500).WithMessage("Las repeticiones deben estar entre 1 y 500.");

        RuleFor(x => x.RestTimeInSeconds)
            .InclusiveBetween(0, 600).WithMessage("El tiempo de descanso debe estar entre 0 y 600 segundos.");

        RuleFor(x => x.Weight)
            .InclusiveBetween(0, 1000).When(x => x.Weight.HasValue)
            .WithMessage("El peso debe estar entre 0 y 1000.");
    }
}
