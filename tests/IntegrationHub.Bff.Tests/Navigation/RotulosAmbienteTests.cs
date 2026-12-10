using IntegrationHub.Bff.Navigation;

namespace IntegrationHub.Bff.Tests.Navigation;

public sealed class RotulosAmbienteTests
{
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
