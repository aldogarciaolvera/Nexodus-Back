using FluentValidation;
using Nexodus_Back.Application.DTOs.User;

namespace Nexodus_Back.Application.Validators;

public class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(x => x.Username)
            .NotEmpty().WithMessage("El nombre de usuario es obligatorio.")
            .MinimumLength(3).WithMessage("El nombre de usuario debe tener al menos 3 caracteres.")
            .MaximumLength(50).WithMessage("El nombre de usuario no puede superar los 50 caracteres.");

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("El correo es obligatorio.")
            .MaximumLength(254).WithMessage("El correo no puede superar los 254 caracteres.")
            .EmailAddress().WithMessage("El correo es inválido.");

        RuleFor(x => x.PhoneNumber)
            .MaximumLength(30).When(x => !string.IsNullOrEmpty(x.PhoneNumber))
            .WithMessage("El teléfono no puede superar los 30 caracteres.");

        RuleFor(x => x.Weight)
            .InclusiveBetween(0, 500).WithMessage("El peso debe estar entre 0 y 500 kg.");

        RuleFor(x => x.Height)
            .InclusiveBetween(0, 3.0).WithMessage("La altura debe estar entre 0 y 3.0 m.");
    }
}
