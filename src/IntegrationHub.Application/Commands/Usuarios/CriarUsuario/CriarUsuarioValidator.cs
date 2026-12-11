using FluentValidation;
using IntegrationHub.Application.Common.Validation;
using IntegrationHub.Domain.Usuarios;

namespace IntegrationHub.Application.Commands.Usuarios.CriarUsuario;

public sealed class CriarUsuarioValidator : AbstractValidator<CriarUsuarioRequest>
{
    public CriarUsuarioValidator()
    {
        RuleFor(request => request.Nome).NomeUsuario();
        RuleFor(request => request.Sobrenome).NomeUsuario();
        RuleFor(request => request.Email).EmailUsuario();
        RuleFor(request => request.Perfil)
            .Must(perfil => perfil is PerfilUsuario.Analista or PerfilUsuario.Administrador)
            .WithMessage("Escolha o perfil Analista ou Administrador.");
    }
}
