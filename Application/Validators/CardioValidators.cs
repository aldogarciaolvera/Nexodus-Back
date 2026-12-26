using System;
using System.Collections.Generic;
using FluentValidation;
using Nexodus_Back.Application.DTOs;

namespace Nexodus_Back.Application.Validators;

/// <summary>
/// Validator for persisting a completed cardio session and its live segments.
/// </summary>
public class SaveCardioSessionDtoValidator : AbstractValidator<SaveCardioSessionDto>
{
    private static readonly HashSet<string> ValidEnvironments = new(StringComparer.OrdinalIgnoreCase)
    {
        "Outdoor", "Gym"
    };

    private static readonly HashSet<string> ValidTrackingModes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Manual", "Gps", "GPS", "Live", "Timer"
    };

    private static readonly HashSet<string> ValidSegmentStates = new(StringComparer.OrdinalIgnoreCase)
    {
        "Warmup", "Walking", "Jogging", "Running", "Sprint", "Resting", "Cooldown"
    };

    public SaveCardioSessionDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre de la sesión de cardio es obligatorio.")
            .MaximumLength(150).WithMessage("El nombre no puede exceder 150 caracteres.");

        RuleFor(x => x.Environment)
            .NotEmpty().WithMessage("El entorno es obligatorio.")
            .Must(e => ValidEnvironments.Contains(e.Trim()))
            .WithMessage("El entorno debe ser 'Outdoor' o 'Gym'.");

        RuleFor(x => x.ActivityType)
            .NotEmpty().WithMessage("El tipo de actividad es obligatorio.")
            .MaximumLength(50).WithMessage("El tipo de actividad no puede exceder 50 caracteres.");

        RuleFor(x => x.TrackingMode)
            .NotEmpty().WithMessage("El modo de seguimiento es obligatorio.")
            .Must(m => ValidTrackingModes.Contains(m.Trim()))
            .WithMessage("El modo de seguimiento no es válido.");

        RuleFor(x => x.TotalDurationSeconds)
            .InclusiveBetween(1, 86400).WithMessage("La duración total debe estar entre 1 segundo y 24 horas.");

        RuleFor(x => x.EndTime)
            .GreaterThanOrEqualTo(x => x.StartTime).WithMessage("La hora de fin no puede ser anterior a la de inicio.");

        RuleFor(x => x.DistanceKm)
            .InclusiveBetween(0, 500).When(x => x.DistanceKm.HasValue)
            .WithMessage("La distancia debe estar entre 0 y 500 km.");

        RuleFor(x => x.EstimatedCalories)
            .InclusiveBetween(0, 20000).When(x => x.EstimatedCalories.HasValue)
            .WithMessage("Las calorías estimadas deben estar entre 0 y 20,000.");

        RuleFor(x => x.Notes)
            .MaximumLength(500).When(x => !string.IsNullOrEmpty(x.Notes))
            .WithMessage("Las notas no pueden exceder 500 caracteres.");

        RuleForEach(x => x.Segments).ChildRules(seg =>
        {
            seg.RuleFor(s => s.State)
                .NotEmpty().WithMessage("El estado del segmento es obligatorio.")
                .Must(st => ValidSegmentStates.Contains(st.Trim()))
                .WithMessage("El estado del segmento no es válido.");

            seg.RuleFor(s => s.DurationSeconds)
                .InclusiveBetween(0, 86400).WithMessage("La duración del segmento no puede ser negativa ni superar 24 horas.");
        });
    }
}

/// <summary>
/// Validator for AI-generated cardio workout plan requests.
/// </summary>
public class GenerateAiCardioRequestDtoValidator : AbstractValidator<GenerateAiCardioRequestDto>
{
    private static readonly HashSet<string> ValidEnvironments = new(StringComparer.OrdinalIgnoreCase)
    {
        "Outdoor", "Gym"
    };

    private static readonly HashSet<string> ValidModalities = new(StringComparer.OrdinalIgnoreCase)
    {
        "Walking", "Jogging", "Running", "Mixed"
    };

    public GenerateAiCardioRequestDtoValidator()
    {
        RuleFor(x => x.Environment)
            .Must(e => !string.IsNullOrWhiteSpace(e) && ValidEnvironments.Contains(e.Trim()))
            .WithMessage("El entorno debe ser 'Outdoor' o 'Gym'.");

        RuleFor(x => x.Modality)
            .Must(m => !string.IsNullOrWhiteSpace(m) && ValidModalities.Contains(m.Trim()))
            .WithMessage("La modalidad debe ser 'Walking', 'Jogging', 'Running' o 'Mixed'.");

        RuleFor(x => x.DurationMinutes)
            .InclusiveBetween(5, 180).WithMessage("La duración debe estar entre 5 y 180 minutos.");

        RuleFor(x => x.DifficultyLevel)
            .MaximumLength(50).WithMessage("El nivel de dificultad no puede exceder 50 caracteres.");

        RuleFor(x => x.Prompt)
            .MaximumLength(500).When(x => !string.IsNullOrEmpty(x.Prompt))
            .WithMessage("La descripción no puede superar los 500 caracteres.");

        RuleFor(x => x.UserWeightKg)
            .InclusiveBetween(20, 300).When(x => x.UserWeightKg.HasValue)
            .WithMessage("El peso corporal debe estar entre 20 y 300 kg.");
    }
}
