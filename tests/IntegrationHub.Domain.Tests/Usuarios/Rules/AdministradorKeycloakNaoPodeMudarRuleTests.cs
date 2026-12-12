using IntegrationHub.Domain.Usuarios.Rules;

namespace IntegrationHub.Domain.Tests.Usuarios.Rules;

public sealed class AdministradorKeycloakNaoPodeMudarRuleTests
{
    [Fact]
    public void DeveQuebrarSoQuandoOAlvoForAdministradorDoKeycloak_QuandoConferir()
    {
        var administrador = new AdministradorKeycloakNaoPodeMudarRule(alvoEhAdministradorKeycloak: true);
        var outro = new AdministradorKeycloakNaoPodeMudarRule(alvoEhAdministradorKeycloak: false);

        administrador.IsBroken().ShouldBeTrue();
        outro.IsBroken().ShouldBeFalse();
    }

    [Fact]
    public void DeveTerOCodigoEOTexto_QuandoQuebrar()
    {
        var regra = new AdministradorKeycloakNaoPodeMudarRule(alvoEhAdministradorKeycloak: true);

        regra.Code.ShouldBe("usuarios.administrador_keycloak");
        regra.Message.ShouldBe("Não é possível alterar um administrador do Keycloak pelo hub.");
    }
}
