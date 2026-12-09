using IntegrationHub.Domain.Crm;

namespace IntegrationHub.Domain.Tests.Crm;

public sealed class ObjetoCrmTests
{
    [Fact]
    public void DeveTerContaContatoEOportunidade_QuandoListarOsValores()
    {
        var valores = Enum.GetNames<ObjetoCrm>();

        valores.ShouldBe(["Conta", "Contato", "Oportunidade"]);
    }
}
