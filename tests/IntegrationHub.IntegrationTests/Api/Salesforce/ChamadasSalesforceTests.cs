using Alba;
using static IntegrationHub.IntegrationTests.Api.Salesforce.ConsultasSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.Salesforce;

// Cada rota gasta uma chamada da cota do Salesforce: nada de contagem nem de leitura a mais.
public sealed class ChamadasSalesforceTests(Infraestrutura infraestrutura)
{
    [Fact]
    public async Task DeveFazerUmaChamadaSoAoServicesData_QuandoChamarCadaRotaDoSalesforce()
    {
        using var salesforce = new SalesforceFalso();
        ResponderComRegistros(salesforce);
        AtualizacoesSalesforceTeste.ResponderAtualizado(salesforce);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var chamadasPorRota = new List<string>();
        foreach (var consulta in Todas)
        {
            var antes = salesforce.ChamadasApi().Count;
            await host.Scenario(cenario =>
            {
                cenario.Get.Url(consulta.Url);
                cenario.WithBearerToken(TokenAnalista());
                cenario.StatusCodeShouldBe(200);
            });
            var daRota = salesforce.ChamadasApi().Skip(antes).ToList();
            chamadasPorRota.Add($"{consulta.Url}: {string.Join(", ", daRota.Select(chamada => $"{chamada.Method} {chamada.Path}"))}");
        }

        // O PATCH vai direto ao registro, sem ler antes.
        foreach (var atualizacao in AtualizacoesSalesforceTeste.Todas)
        {
            var antes = salesforce.ChamadasApi().Count;
            await host.Scenario(cenario =>
            {
                cenario.Post.Json(atualizacao.Corpo).ToUrl(atualizacao.Url);
                cenario.ConfigureHttpContext(contexto => contexto.Request.Method = "PATCH");
                cenario.WithBearerToken(AtualizacoesSalesforceTeste.TokenAdmin());
                cenario.StatusCodeShouldBe(204);
            });
            var daRota = salesforce.ChamadasApi().Skip(antes).ToList();
            chamadasPorRota.Add($"{atualizacao.Url}: {string.Join(", ", daRota.Select(chamada => $"{chamada.Method} {chamada.Path}"))}");
        }

        chamadasPorRota.ShouldBe(Todas.Select(consulta => $"{consulta.Url}: GET {SalesforceFalso.CaminhoDaApi}query")
            .Concat(AtualizacoesSalesforceTeste.Todas.Select(atualizacao =>
                $"{atualizacao.Url}: PATCH {SalesforceFalso.CaminhoDaApi}{atualizacao.Caminho}")));
        salesforce.Consultas().Count.ShouldBe(Todas.Length);
        salesforce.Consultas().ShouldAllBe(soql => !soql.Contains("COUNT(", StringComparison.OrdinalIgnoreCase));
    }
}
