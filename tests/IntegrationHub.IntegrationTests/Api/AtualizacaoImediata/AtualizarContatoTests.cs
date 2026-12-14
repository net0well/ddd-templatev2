using Alba;
using IntegrationHub.IntegrationTests.Api.Salesforce;
using static IntegrationHub.IntegrationTests.Api.Salesforce.AtualizacoesSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.AtualizacaoImediata;

public sealed class AtualizarContatoTests(Infraestrutura infraestrutura)
{
    private const string CaminhoNoSalesforce = $"sobjects/Contact/{IdContato}";

    [Fact]
    public async Task DeveGravarEmailTelefoneECargoEResponder204_QuandoUmAdminAtualizar()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.Responder("PATCH", CaminhoNoSalesforce, 204);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await AtualizarAsync(host,
            """{"email":"contato.teste@example.com","telefone":"+55 11 5555-0200","cargo":"Gerente de Compras"}""");

        resultado.Context.Response.StatusCode.ShouldBe(204);
        (await resultado.ReadAsTextAsync()).ShouldBeEmpty();
        var chamada = salesforce.ChamadasApi().ShouldHaveSingleItem();
        $"{chamada.Method} {chamada.Path}".ShouldBe($"PATCH {SalesforceFalso.CaminhoDaApi}{CaminhoNoSalesforce}");
        CorpoJson(chamada.Body).ShouldBe("""{"Email":"contato.teste@example.com","Phone":"+55 11 5555-0200","Title":"Gerente de Compras"}""");
    }

    // O cargo ausente e o telefone nulo não mudam no Salesforce: ficam fora do JSON.
    [Fact]
    public async Task DeveEnviarSoOsCamposPreenchidosSemNull_QuandoOCorpoTiverCampoAusenteOuNulo()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.Responder("PATCH", CaminhoNoSalesforce, 204);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await AtualizarAsync(host, """{"email":"contato.teste@example.com","telefone":null}""");

        resultado.Context.Response.StatusCode.ShouldBe(204);
        var corpo = salesforce.ChamadasApi().ShouldHaveSingleItem().Body;
        CorpoJson(corpo).ShouldBe("""{"Email":"contato.teste@example.com"}""");
        corpo.ShouldNotBeNull().ShouldNotContain("null");
    }

    private static Task<IScenarioResult> AtualizarAsync(IAlbaHost host, string corpo) =>
        host.Scenario(cenario =>
        {
            cenario.Post.Url($"/api/v1/contatos/{IdContato}");
            cenario.ConfigureHttpContext(contexto =>
            {
                contexto.Request.Method = "PATCH";
                contexto.Request.ContentType = "application/json";
                contexto.Request.Body = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(corpo));
            });
            cenario.WithBearerToken(TokenAdmin());
            cenario.IgnoreStatusCode();
        });
}
