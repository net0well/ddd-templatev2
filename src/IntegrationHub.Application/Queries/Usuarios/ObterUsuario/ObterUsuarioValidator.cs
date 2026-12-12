using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.Application.Queries.Usuarios.ObterUsuario;

public sealed class ObterUsuarioValidator : AbstractValidator<ObterUsuarioRequest>
{
    public ObterUsuarioValidator() => RuleFor(request => request.Id).IdUsuario();
}
