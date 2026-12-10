using Alba;
using IntegrationHub.Web.Status;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace IntegrationHub.Web.Tests.Status;

// Api falsa no WireMock no lugar do GET /api/v1/status, com o JSON que a Api devolve (camelCase, enum em texto).
public sealed class ClienteDaApiTests(Infraestrutura infraestrutura)
{
    private const string CaminhoDoStatus = "/api/v1/status";
    private static readonly Guid MapeamentoDoStatus = Guid.Parse("9c1e7a52-3d4b-4f60-8a71-2b5c6d7e8f90");

    private const string StatusComData = """
        {
          "aplicacao": "IntegrationHub",
          "ambiente": "Production",
          "versao": "1.0.0+0de3ba1",
          "dataDaVersao": "2026-12-09T21:14:03+00:00",
          "dependencias": [
            { "nome": "PostgreSQL", "situacao": "Conectado", "tempoDeRespostaEmMs": 12 },
            { "nome": "RabbitMQ", "situacao": "Erro", "tempoDeRespostaEmMs": 3002 }
          ],
          "conectores": [ "Salesforce" ]
        }
        """;

    private const string StatusSemData = """
        {
          "aplicacao": "IntegrationHub",
          "ambiente": "Development",
          "versao": "",
          "dataDaVersao": null,
          "dependencias": [],
          "conectores": []
        }
        """;

    [Fact]
    public async Task DeveChamarOStatusComOTokenDoUsuario_QuandoConsultar()
    {
        using var api = WireMockServer.Start();
        await using var host = await IniciarAsync(api);
        var cliente = host.Services.GetRequiredService<ClienteDaApi>();
        var cancelamento = TestContext.Current.CancellationToken;

        Responder(api, 200, StatusComData);
        var comData = await cliente.ObterStatusAsync("access-token-do-usuario", cancelamento);
        Responder(api, 200, StatusSemData);
        var semData = await cliente.ObterStatusAsync("access-token-renovado", cancelamento);

        var chamadas = api.LogEntries.Select(entrada => entrada.RequestMessage.ShouldNotBeNull()).ToList();
        chamadas.Select(chamada => (chamada.Method, chamada.Path)).ShouldBe([("GET", CaminhoDoStatus), ("GET", CaminhoDoStatus)]);
        chamadas.Select(chamada => chamada.Headers!["Authorization"].ShouldHaveSingleItem())
            .ShouldBe(["Bearer access-token-do-usuario", "Bearer access-token-renovado"]);

        comData.ShouldNotBeNull();
        comData.Aplicacao.ShouldBe("IntegrationHub");
        comData.Ambiente.ShouldBe("Production");
        comData.Versao.ShouldBe("1.0.0+0de3ba1");
        comData.DataDaVersao.ShouldBe(new DateTimeOffset(2026, 12, 9, 21, 14, 3, TimeSpan.Zero));
        comData.Dependencias.ShouldBe([new DependenciaDaApi("PostgreSQL", "Conectado", 12), new DependenciaDaApi("RabbitMQ", "Erro", 3002)]);
        comData.Conectores.ShouldBe(["Salesforce"]);

        semData.ShouldNotBeNull();
        semData.Ambiente.ShouldBe("Development");
        semData.Versao.ShouldBeEmpty();
        semData.DataDaVersao.ShouldBeNull();
        semData.Dependencias.ShouldBeEmpty();
        semData.Conectores.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveDevolverNulo_QuandoAApiFalharOuDemorar()
    {
        using var api = WireMockServer.Start();
        await using var host = await IniciarAsync(api);
        var cliente = host.Services.GetRequiredService<ClienteDaApi>();
        // Limite menor que os 10 s do Web, para o teste não esperar 10 s; os 10 s são conferidos no fim.
        using var httpComLimiteCurto = new HttpClient { BaseAddress = new Uri(api.Url!), Timeout = TimeSpan.FromSeconds(1) };
        var clienteComLimiteCurto = new ClienteDaApi(httpComLimiteCurto);
        var cancelamento = TestContext.Current.CancellationToken;

        Responder(api, 500, """{ "title": "Erro interno" }""");
        var com500 = await cliente.ObterStatusAsync("access-token-do-usuario", cancelamento);
        Responder(api, 401, "");
        var com401 = await cliente.ObterStatusAsync("access-token-do-usuario", cancelamento);
        Responder(api, 200, StatusComData, atraso: TimeSpan.FromSeconds(2));
        var comAtraso = await clienteComLimiteCurto.ObterStatusAsync("access-token-do-usuario", cancelamento);
        api.Stop();
        var comPortaFechada = await cliente.ObterStatusAsync("access-token-do-usuario", cancelamento);

        com500.ShouldBeNull();
        com401.ShouldBeNull();
        comAtraso.ShouldBeNull();
        comPortaFechada.ShouldBeNull();
        using var httpDoWeb = host.Services.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(ClienteDaApi));
        httpDoWeb.Timeout.ShouldBe(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task DeveDevolverNulo_QuandoAApiResponder200SemUmStatusValido()
    {
        using var api = WireMockServer.Start();
        await using var host = await IniciarAsync(api);
        var cliente = host.Services.GetRequiredService<ClienteDaApi>();
        var cancelamento = TestContext.Current.CancellationToken;

        Responder(api, 200, "isto não é json");
        var semJson = await cliente.ObterStatusAsync("access-token-do-usuario", cancelamento);
        Responder(api, 200, "{}");
        var semCampos = await cliente.ObterStatusAsync("access-token-do-usuario", cancelamento);
        Responder(api, 200, StatusComData.Replace("\"aplicacao\": \"IntegrationHub\"", "\"aplicacao\": null", StringComparison.Ordinal));
        var comCampoNulo = await cliente.ObterStatusAsync("access-token-do-usuario", cancelamento);

        semJson.ShouldBeNull();
        semCampos.ShouldBeNull();
        comCampoNulo.ShouldBeNull();
    }

    [Fact]
    public async Task DeveDeixarOCancelamentoSeguir_QuandoQuemChamouCancelar()
    {
        using var api = WireMockServer.Start();
        Responder(api, 200, StatusComData, atraso: TimeSpan.FromSeconds(2));
        using var http = new HttpClient { BaseAddress = new Uri(api.Url!), Timeout = TimeSpan.FromSeconds(10) };
        var cliente = new ClienteDaApi(http);
        using var cancelamento = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancelamento.CancelAfter(TimeSpan.FromMilliseconds(200));

        await Should.ThrowAsync<OperationCanceledException>(() => cliente.ObterStatusAsync("access-token-do-usuario", cancelamento.Token));
    }

    private Task<IAlbaHost> IniciarAsync(WireMockServer api) =>
        WebDeTeste.IniciarAsync(infraestrutura, builder => builder.UseSetting("Api:UrlBase", api.Url));

    private static void Responder(WireMockServer api, int status, string corpo, TimeSpan? atraso = null)
    {
        var resposta = Response.Create()
            .WithStatusCode(status)
            .WithHeader("Content-Type", "application/json")
            .WithBody(corpo);
        if (atraso is not null)
            resposta = resposta.WithDelay(atraso.Value);

        api.Given(Request.Create().WithPath(CaminhoDoStatus).UsingGet())
            .WithGuid(MapeamentoDoStatus)
            .RespondWith(resposta);
    }
}
