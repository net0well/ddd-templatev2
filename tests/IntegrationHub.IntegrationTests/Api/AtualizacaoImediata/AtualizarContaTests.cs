using Alba;
using IntegrationHub.IntegrationTests.Api.Salesforce;
using static IntegrationHub.IntegrationTests.Api.Salesforce.AtualizacoesSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.AtualizacaoImediata;

public sealed class AtualizarContaTests(Infraestrutura infraestrutura)
{
    private const string CaminhoNoSalesforce = $"sobjects/Account/{IdConta}";

    [Fact]
    public async Task DeveGravarNomeTelefoneSiteESetorEResponder204_QuandoUmAdminAtualizar()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.Responder("PATCH", CaminhoNoSalesforce, 204);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        // Os textos chegam ao Salesforce aparados.
        var resultado = await AtualizarAsync(host,
            new { nome = "  Conta Teste  ", telefone = "+55 11 5555-0100", site = "https://conta-teste.example.com", setor = "Technology" });

        resultado.Context.Response.StatusCode.ShouldBe(204);
        (await resultado.ReadAsTextAsync()).ShouldBeEmpty();
        var chamada = salesforce.ChamadasApi().ShouldHaveSingleItem();
        chamada.Method.ShouldBe("PATCH");
        chamada.Path.ShouldBe(SalesforceFalso.CaminhoDaApi + CaminhoNoSalesforce);
        CorpoJson(chamada.Body).ShouldBe("""{"Name":"Conta Teste","Phone":"+55 11 5555-0100","Website":"https://conta-teste.example.com","Industry":"Technology"}""");
    }

    [Fact]
    public async Task DeveFazerUmPatchSoSemLerAntes_QuandoAtualizar()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.Responder("PATCH", CaminhoNoSalesforce, 204);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await AtualizarAsync(host, new { setor = "Technology" });

        resultado.Context.Response.StatusCode.ShouldBe(204);
        salesforce.ChamadasApi().Select(chamada => $"{chamada.Method} {chamada.Path}")
            .ShouldBe([$"PATCH {SalesforceFalso.CaminhoDaApi}{CaminhoNoSalesforce}"]);
    }

    private static Task<IScenarioResult> AtualizarAsync(IAlbaHost host, object corpo) =>
        host.Scenario(cenario =>
        {
            cenario.Post.Json(corpo).ToUrl($"/api/v1/contas/{IdConta}");
            cenario.ConfigureHttpContext(contexto => contexto.Request.Method = "PATCH");
            cenario.WithBearerToken(TokenAdmin());
            cenario.IgnoreStatusCode();
        });
}
