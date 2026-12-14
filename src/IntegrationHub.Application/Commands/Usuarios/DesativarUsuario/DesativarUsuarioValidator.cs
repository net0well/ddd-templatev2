using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.Application.Commands.Usuarios.DesativarUsuario;

public sealed class DesativarUsuarioValidator : AbstractValidator<DesativarUsuarioRequest>
{
    public DesativarUsuarioValidator() => RuleFor(request => request.Id).IdUsuario();
}
