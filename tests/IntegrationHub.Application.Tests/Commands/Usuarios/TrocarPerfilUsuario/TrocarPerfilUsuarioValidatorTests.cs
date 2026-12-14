using IntegrationHub.Application.Commands.Usuarios.TrocarPerfilUsuario;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Usuarios;

namespace IntegrationHub.Application.Tests.Commands.Usuarios.TrocarPerfilUsuario;

public sealed class TrocarPerfilUsuarioValidatorTests
{
    private const string Id = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";

    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste");

    private readonly TrocarPerfilUsuarioValidator _validator = new();

    [Theory]
    [InlineData(PerfilUsuario.Analista)]
    [InlineData(PerfilUsuario.Administrador)]
    public void DeveAceitar_QuandoOPerfilForAnalistaOuAdministrador(PerfilUsuario perfil)
    {
        _validator.Validate(new TrocarPerfilUsuarioRequest(Id, perfil, Autor)).IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(PerfilUsuario.SemPerfil)]
    [InlineData((PerfilUsuario)99)]
    public void DeveRecusarOPerfil_QuandoNaoForAnalistaNemAdministrador(PerfilUsuario perfil)
    {
        var erro = _validator.Validate(new TrocarPerfilUsuarioRequest(Id, perfil, Autor)).Errors.ShouldHaveSingleItem();

        erro.PropertyName.ShouldBe(nameof(TrocarPerfilUsuarioRequest.Perfil));
        erro.ErrorMessage.ShouldBe("Escolha o perfil Analista ou Administrador.");
    }

    [Fact]
    public void DeveRecusarOId_QuandoEstiverForaDoFormato()
    {
        var erro = _validator.Validate(new TrocarPerfilUsuarioRequest("admin.teste", PerfilUsuario.Analista, Autor)).Errors.ShouldHaveSingleItem();

        erro.PropertyName.ShouldBe(nameof(TrocarPerfilUsuarioRequest.Id));
        erro.ErrorMessage.ShouldBe("Informe um id de usuário válido.");
    }
}
