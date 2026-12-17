using System;
using System.Collections.Generic;
using FluentValidation;
using Nexodus_Back.Application.DTOs.Diet;

namespace Nexodus_Back.Application.Validators;

public class AnalyzeFoodImageRequestDtoValidator : AbstractValidator<AnalyzeFoodImageRequestDto>
{
    private const int MaxBase64Length = 14_000_000; // ~10 MB binary image
    private static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/jpg", "image/png", "image/webp", "image/heic", "image/heif"
    };

    public AnalyzeFoodImageRequestDtoValidator()
    {
        RuleFor(x => x.Base64Image)
            .NotEmpty().WithMessage("La imagen en formato base64 es obligatoria para el análisis de Nexodus Lens.")
            .MaximumLength(MaxBase64Length).WithMessage("La imagen excede el tamaño máximo permitido (10 MB).")
            .Must(BeValidBase64Image).WithMessage("La imagen no tiene un formato base64 válido.");

        When(x => !string.IsNullOrWhiteSpace(x.MimeType), () =>
        {
            RuleFor(x => x.MimeType!)
                .Must(m => AllowedMimeTypes.Contains(m.Trim()))
                .WithMessage("Tipo MIME de imagen no soportado. Usa JPEG, PNG, WEBP, HEIC o HEIF.");
        });

        When(x => !string.IsNullOrEmpty(x.AdditionalContext), () =>
        {
            RuleFor(x => x.AdditionalContext)
                .MaximumLength(500).WithMessage("El contexto adicional no puede superar los 500 caracteres.");
        });

        When(x => !string.IsNullOrEmpty(x.Hint), () =>
        {
            RuleFor(x => x.Hint)
                .MaximumLength(500).WithMessage("La pista adicional no puede superar los 500 caracteres.");
        });
    }

    private static bool BeValidBase64Image(string? base64)
    {
        if (string.IsNullOrWhiteSpace(base64)) return false;
        var clean = base64.Trim();
        var commaIndex = clean.IndexOf(',');
        if (commaIndex >= 0 && clean[..commaIndex].Contains("base64", StringComparison.OrdinalIgnoreCase))
        {
            clean = clean[(commaIndex + 1)..].Trim();
        }
        if (clean.Length == 0 || clean.Length % 4 != 0) return false;
        var buffer = new Span<byte>(new byte[(clean.Length * 3) / 4]);
        return Convert.TryFromBase64String(clean, buffer, out _);
    }
}

