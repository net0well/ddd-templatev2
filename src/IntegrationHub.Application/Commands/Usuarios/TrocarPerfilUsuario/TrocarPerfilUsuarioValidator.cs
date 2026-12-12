using FluentValidation;
using IntegrationHub.Application.Common.Validation;
using IntegrationHub.Domain.Usuarios;

namespace IntegrationHub.Application.Commands.Usuarios.TrocarPerfilUsuario;

public sealed class TrocarPerfilUsuarioValidator : AbstractValidator<TrocarPerfilUsuarioRequest>
{
    public TrocarPerfilUsuarioValidator()
    {
        RuleFor(request => request.Id).IdUsuario();
        RuleFor(request => request.Perfil)
            .Must(perfil => perfil is PerfilUsuario.Analista or PerfilUsuario.Administrador)
            .WithMessage("Escolha o perfil Analista ou Administrador.");
    }
}
