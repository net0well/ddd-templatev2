using IntegrationHub.Web.Navigation;

namespace IntegrationHub.Web.Tests.Navigation;

public sealed class RotulosAmbienteTests
{
    [Fact]
    public void DeveTraduzirOAmbiente_QuandoMontarOResumo()
    {
        RotulosAmbiente.Rotulo("Development").ShouldBe("Desenvolvimento");
        RotulosAmbiente.Rotulo("Production").ShouldBe("Produção");
        // O ASP.NET Core não diferencia maiúsculas no nome do ambiente.
        RotulosAmbiente.Rotulo("production").ShouldBe("Produção");
        // Sem rótulo em português, o ambiente aparece com o próprio nome (o Staging não é um ambiente do hub).
        RotulosAmbiente.Rotulo("Staging").ShouldBe("Staging");
        RotulosAmbiente.Rotulo("QA").ShouldBe("QA");
    }

    [Fact]
    public void DeveDarASigla_QuandoMontarOSelo()
    {
        RotulosAmbiente.Sigla("Development").ShouldBe("DEV");
        RotulosAmbiente.Sigla("Production").ShouldBe("PRD");
        RotulosAmbiente.Sigla("production").ShouldBe("PRD");
        // Sem sigla, o ambiente aparece com o próprio nome.
        RotulosAmbiente.Sigla("Staging").ShouldBe("Staging");
        RotulosAmbiente.Sigla("QA").ShouldBe("QA");
    }

    [Fact]
    public void DeveDarACorDoSelo_QuandoMontarOSelo()
    {
        RotulosAmbiente.Cor("Development").ShouldBe("dev");
        RotulosAmbiente.Cor("development").ShouldBe("dev");
        RotulosAmbiente.Cor("Production").ShouldBe("prd");
        // Ambiente desconhecido recebe a cor de produção, a mais cautelosa.
        RotulosAmbiente.Cor("Staging").ShouldBe("prd");
        RotulosAmbiente.Cor("QA").ShouldBe("prd");
    }
}
