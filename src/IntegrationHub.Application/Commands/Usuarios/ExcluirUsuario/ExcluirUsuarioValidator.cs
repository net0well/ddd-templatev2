using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.Application.Commands.Usuarios.ExcluirUsuario;

public sealed class ExcluirUsuarioValidator : AbstractValidator<ExcluirUsuarioRequest>
{
    public ExcluirUsuarioValidator() => RuleFor(request => request.Id).IdUsuario();
}
