using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.Application.Commands.Usuarios.ReativarUsuario;

public sealed class ReativarUsuarioValidator : AbstractValidator<ReativarUsuarioRequest>
{
    public ReativarUsuarioValidator() => RuleFor(request => request.Id).IdUsuario();
}
