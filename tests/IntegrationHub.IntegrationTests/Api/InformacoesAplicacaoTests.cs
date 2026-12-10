using System.Reflection;
using IntegrationHub.Api.Status;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class InformacoesAplicacaoTests
{
    [Fact]
    public void DeveListarSoOsConectoresEmOrdem_QuandoHouverVariasReferencias()
    {
        AssemblyName[] referencias =
        [
            new("IntegrationHub.Connectors.Zendesk"),
            new("System.Runtime"),
            new("IntegrationHub.Connectors.Salesforce"),
            new("IntegrationHub.Application"),
            new("IntegrationHub.Connectors.Totvs"),
            new("IntegrationHub.ConnectorsExtras"),
        ];

        var conectores = InformacoesAplicacao.LerConectores(referencias);
        var semConector = InformacoesAplicacao.LerConectores([new AssemblyName("System.Runtime"), new AssemblyName("IntegrationHub.Domain")]);

        conectores.ShouldBe(["Salesforce", "Totvs", "Zendesk"]);
        semConector.ShouldBeEmpty();
    }
}
