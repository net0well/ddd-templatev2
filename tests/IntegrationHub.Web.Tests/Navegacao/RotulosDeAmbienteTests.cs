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

    [Fact]
    public void DeveDarACorDoSelo_QuandoMontarOSelo()
    {
        RotulosDeAmbiente.Cor("Development").ShouldBe("dev");
        RotulosDeAmbiente.Cor("Staging").ShouldBe("hml");
        RotulosDeAmbiente.Cor("staging").ShouldBe("hml");
        RotulosDeAmbiente.Cor("Production").ShouldBe("prd");
        // Ambiente desconhecido recebe a cor de produção, a mais cautelosa.
        RotulosDeAmbiente.Cor("QA").ShouldBe("prd");
    }
}
