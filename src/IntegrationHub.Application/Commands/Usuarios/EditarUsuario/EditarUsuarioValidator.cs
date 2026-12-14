using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.Application.Commands.Usuarios.EditarUsuario;

public sealed class EditarUsuarioValidator : AbstractValidator<EditarUsuarioRequest>
{
    public EditarUsuarioValidator()
    {
        RuleFor(request => request.Id).IdUsuario();
        RuleFor(request => request.Nome).NomeUsuario();
        RuleFor(request => request.Sobrenome).NomeUsuario();
        RuleFor(request => request.Email).EmailUsuario();
    }
}
