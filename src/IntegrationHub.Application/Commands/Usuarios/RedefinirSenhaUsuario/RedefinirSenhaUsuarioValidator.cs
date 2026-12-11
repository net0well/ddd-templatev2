using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.Application.Commands.Usuarios.RedefinirSenhaUsuario;

public sealed class RedefinirSenhaUsuarioValidator : AbstractValidator<RedefinirSenhaUsuarioRequest>
{
    public RedefinirSenhaUsuarioValidator() => RuleFor(request => request.Id).IdUsuario();
}
