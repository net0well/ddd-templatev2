using IntegrationHub.Web.Navegacao;

namespace IntegrationHub.Web.Tests.Navegacao;

public sealed class RotulosDeAmbienteTests
{
    [Fact]
    public void DeveTraduzirOAmbiente_QuandoMontarOSelo()
    {
        RotulosDeAmbiente.Rotulo("Development").ShouldBe("Desenvolvimento");
        RotulosDeAmbiente.Rotulo("Production").ShouldBe("Produção");
        // O ASP.NET Core não diferencia maiúsculas no nome do ambiente.
        RotulosDeAmbiente.Rotulo("production").ShouldBe("Produção");
        // Sem rótulo em português, o ambiente aparece com o próprio nome (o Staging não é um ambiente do hub).
        RotulosDeAmbiente.Rotulo("Staging").ShouldBe("Staging");
        RotulosDeAmbiente.Rotulo("QA").ShouldBe("QA");
    }

    [Fact]
    public void DeveDarACorDoSelo_QuandoMontarOSelo()
    {
        RotulosDeAmbiente.Cor("Development").ShouldBe("dev");
        RotulosDeAmbiente.Cor("development").ShouldBe("dev");
        RotulosDeAmbiente.Cor("Production").ShouldBe("prd");
        // Ambiente desconhecido recebe a cor de produção, a mais cautelosa.
        RotulosDeAmbiente.Cor("Staging").ShouldBe("prd");
        RotulosDeAmbiente.Cor("QA").ShouldBe("prd");
    }
}
