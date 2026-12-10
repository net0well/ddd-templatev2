using IntegrationHub.Web.Navegacao;

namespace IntegrationHub.Web.Tests.Navegacao;

public sealed class RotulosDeAmbienteTests
{
    [Fact]
    public void DeveTraduzirOAmbiente_QuandoMontarOSelo()
    {
        RotulosDeAmbiente.Rotulo("Development").ShouldBe("Desenvolvimento");
        RotulosDeAmbiente.Rotulo("Staging").ShouldBe("Homologação");
        RotulosDeAmbiente.Rotulo("Production").ShouldBe("Produção");
        // O ASP.NET Core não diferencia maiúsculas no nome do ambiente.
        RotulosDeAmbiente.Rotulo("staging").ShouldBe("Homologação");
        RotulosDeAmbiente.Rotulo("QA").ShouldBe("QA");
    }
}
