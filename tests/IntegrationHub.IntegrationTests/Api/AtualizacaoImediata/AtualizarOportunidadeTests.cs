using Alba;
using IntegrationHub.IntegrationTests.Api.Salesforce;
using static IntegrationHub.IntegrationTests.Api.Salesforce.AtualizacoesSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.AtualizacaoImediata;

public sealed class AtualizarOportunidadeTests(Infraestrutura infraestrutura)
{
    private const string CaminhoNoSalesforce = $"sobjects/Opportunity/{IdOportunidade}";

    // O valor chega ao Salesforce como número e a data de fechamento como yyyy-MM-dd.
    [Fact]
    public async Task DeveGravarEtapaValorEDataEResponder204_QuandoUmAdminAtualizar()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.Responder("PATCH", CaminhoNoSalesforce, 204);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await host.Scenario(cenario =>
        {
            cenario.Post.Url($"/api/v1/oportunidades/{IdOportunidade}");
            cenario.ConfigureHttpContext(contexto =>
            {
                contexto.Request.Method = "PATCH";
                contexto.Request.ContentType = "application/json";
                contexto.Request.Body = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
                    """{"etapa":"Prospecting","valor":10000.5,"dataFechamento":"2027-01-15"}"""));
            });
            cenario.WithBearerToken(TokenAdmin());
            cenario.IgnoreStatusCode();
        });

        resultado.Context.Response.StatusCode.ShouldBe(204);
        (await resultado.ReadAsTextAsync()).ShouldBeEmpty();
        var chamada = salesforce.ChamadasApi().ShouldHaveSingleItem();
        $"{chamada.Method} {chamada.Path}".ShouldBe($"PATCH {SalesforceFalso.CaminhoDaApi}{CaminhoNoSalesforce}");
        CorpoJson(chamada.Body).ShouldBe("""{"StageName":"Prospecting","Amount":10000.5,"CloseDate":"2027-01-15"}""");
    }
}
