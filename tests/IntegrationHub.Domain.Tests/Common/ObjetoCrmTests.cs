using IntegrationHub.Domain.Common;

namespace IntegrationHub.Domain.Tests.Common;

public sealed class ObjetoCrmTests
{
    [Fact]
    public void DeveTerContaContatoEOportunidade_QuandoListarOsValores()
    {
        var valores = Enum.GetNames<ObjetoCrm>();

        valores.ShouldBe(["Conta", "Contato", "Oportunidade"]);
    }
}
