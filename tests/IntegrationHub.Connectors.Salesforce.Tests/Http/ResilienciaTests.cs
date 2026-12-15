using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Connectors.Salesforce.Http;
using IntegrationHub.Connectors.Salesforce.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WireMock;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Types;
using WireMock.Util;

namespace IntegrationHub.Connectors.Salesforce.Tests.Http;

public sealed class ResilienciaTests
{
    [Fact]
    public async Task DeveRepetirAConsultaAteDuasVezes_QuandoOSalesforceFalharDeFormaTransitoria()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Servidor.Given(Request.Create().WithPath(SalesforceFalso.CaminhoDaApi + "query").UsingGet())
            .InScenario("instavel")
            .WillSetStateTo("segunda")
            .RespondWith(SalesforceFalso.Json(503, new[] { new { message = "Server is unavailable", errorCode = "SERVER_UNAVAILABLE" } }));
        salesforce.Servidor.Given(Request.Create().WithPath(SalesforceFalso.CaminhoDaApi + "query").UsingGet())
            .InScenario("instavel")
            .WhenStateIs("segunda")
            .WillSetStateTo("terceira")
            .RespondWith(SalesforceFalso.Json(503, new[] { new { message = "Server is unavailable", errorCode = "SERVER_UNAVAILABLE" } }));
        salesforce.Servidor.Given(Request.Create().WithPath(SalesforceFalso.CaminhoDaApi + "query").UsingGet())
            .InScenario("instavel")
            .WhenStateIs("terceira")
            .RespondWith(SalesforceFalso.Json(200, new
            {
                totalSize = 1,
                done = true,
                records = new[] { new { attributes = new { type = "Lead" }, Id = "00QgL00000m8lSjUAI", Name = "Lara Teste" } }
            }));
        // Com 503 em toda tentativa, o conector desiste depois da segunda repetição.
        using var semResposta = new SalesforceFalso();
        semResposta.ResponderAoToken("token-de-teste");
        semResposta.Responder("GET", "query", 503, new[] { new { message = "Server is unavailable", errorCode = "SERVER_UNAVAILABLE" } });
        using var host = salesforce.CriarHost();
        using var hostSemResposta = semResposta.CriarHost();
        var cliente = host.Services.GetRequiredService<SalesforceClient>();

        var registros = await cliente.ConsultarAsync<LeadTeste>("SELECT Id, Name FROM Lead LIMIT 1", TestContext.Current.CancellationToken);
        var falha = await Should.ThrowAsync<ServiceUnavailableException>(() => hostSemResposta.Services.GetRequiredService<SalesforceClient>()
            .ConsultarAsync<LeadTeste>("SELECT Id, Name FROM Lead LIMIT 1", TestContext.Current.CancellationToken));

        registros.ShouldBe([new LeadTeste("00QgL00000m8lSjUAI", "Lara Teste")]);
        salesforce.ChamadasApi().Count.ShouldBe(3);
        salesforce.ChamadasApi().ShouldAllBe(chamada => chamada.Method == "GET");
        falha.Codigo.ShouldBe("comum.salesforce_indisponivel");
        semResposta.ChamadasApi().Count.ShouldBe(3);
        semResposta.ChamadasApi().ShouldAllBe(chamada => chamada.Method == "GET");
    }

    // A primeira tentativa passa dos 10 s e é cortada; a repetição responde na hora.
    [Fact]
    public async Task DeveRepetirAConsulta_QuandoATentativaPassarDosDezSegundos()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        var chegadas = 0;
        salesforce.Servidor.Given(Request.Create().WithPath(SalesforceFalso.CaminhoDaApi + "query").UsingGet())
            .RespondWith(Response.Create().WithCallback(async _ =>
            {
                if (Interlocked.Increment(ref chegadas) == 1)
                    await Task.Delay(TimeSpan.FromSeconds(11));

                return new ResponseMessage
                {
                    StatusCode = 200,
                    Headers = new Dictionary<string, WireMockList<string>> { ["Content-Type"] = new("application/json") },
                    BodyData = new BodyData
                    {
                        DetectedBodyType = BodyType.String,
                        BodyAsString = """{"totalSize":1,"done":true,"records":[{"attributes":{"type":"Lead"},"Id":"00QgL00000m8lSjUAI","Name":"Lara Teste"}]}"""
                    }
                };
            }));
        using var host = salesforce.CriarHost();
        var cliente = host.Services.GetRequiredService<SalesforceClient>();

        var registros = await cliente.ConsultarAsync<LeadTeste>("SELECT Id, Name FROM Lead LIMIT 1", TestContext.Current.CancellationToken);

        registros.ShouldBe([new LeadTeste("00QgL00000m8lSjUAI", "Lara Teste")]);
        chegadas.ShouldBe(2);
    }

    // Duas falhas seguidas abrem o circuito; com ele aberto, a consulta seguinte nem sai do hub.
    [Fact]
    public async Task DeveTraduzirEmIndisponivelSemChamarOSalesforce_QuandoOCircuitoEstiverAberto()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Responder("PATCH", "sobjects/Contact/003gL00001MkfZHQAZ", 503, new[] { new { message = "Server is unavailable", errorCode = "SERVER_UNAVAILABLE" } });
        salesforce.Responder("GET", "query", 200, new { totalSize = 0, done = true, records = Array.Empty<object>() });
        var logs = new ColetorLogs();
        // O mínimo padrão de 100 chamadas na amostra fica em 2 no teste, para o circuito abrir com duas falhas.
        using var host = salesforce.CriarHost(logs, configurar: servicos => servicos.Configure<HttpStandardResilienceOptions>(
            $"{nameof(SalesforceClient)}-standard", resiliencia => resiliencia.CircuitBreaker.MinimumThroughput = 2));
        var cliente = host.Services.GetRequiredService<SalesforceClient>();

        for (var falhas = 0; falhas < 2; falhas++)
            await Should.ThrowAsync<ServiceUnavailableException>(() =>
                cliente.AtualizarAsync("Contact", "003gL00001MkfZHQAZ", new { Title = "Comprador" }, TestContext.Current.CancellationToken));
        var falha = await Should.ThrowAsync<ServiceUnavailableException>(() =>
            cliente.ConsultarAsync<LeadTeste>("SELECT Id, Name FROM Lead LIMIT 1", TestContext.Current.CancellationToken));

        falha.Codigo.ShouldBe("comum.salesforce_indisponivel");
        falha.Message.ShouldBe("Não foi possível falar com o Salesforce. Tente de novo em alguns minutos.");
        salesforce.ChamadasApi().Select(chamada => chamada.Method).ShouldBe(["PATCH", "PATCH"]);
        logs.Da<SalesforceIndisponivelHandler>().Last().ShouldSatisfyAllConditions(
            aviso => aviso.Nivel.ShouldBe(LogLevel.Warning),
            aviso => aviso.Texto.ShouldStartWith("O Salesforce não respondeu ao GET (BrokenCircuitException)."));
    }

    // A consulta poderia ser repetida, mas o pedido de token que falha antes dela não é.
    [Fact]
    public async Task DeveNaoRepetirOPatchNemOPedidoDeToken_QuandoOSalesforceFalhar()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Responder("PATCH", "sobjects/Contact/003gL00001MkfZHQAZ", 503, new[] { new { message = "Server is unavailable", errorCode = "SERVER_UNAVAILABLE" } });
        using var tokenComErro = new SalesforceFalso();
        tokenComErro.ResponderAoTokenComStatus(503, new { error = "server_error" });
        using var host = salesforce.CriarHost();
        using var hostDoToken = tokenComErro.CriarHost();

        await Should.ThrowAsync<ServiceUnavailableException>(() => host.Services.GetRequiredService<SalesforceClient>()
            .AtualizarAsync("Contact", "003gL00001MkfZHQAZ", new { Title = "Comprador" }, TestContext.Current.CancellationToken));
        await Should.ThrowAsync<ServiceUnavailableException>(() => hostDoToken.Services.GetRequiredService<SalesforceClient>()
            .ConsultarAsync<LeadTeste>("SELECT Id, Name FROM Lead LIMIT 1", TestContext.Current.CancellationToken));

        salesforce.ChamadasApi().ShouldHaveSingleItem().Method.ShouldBe("PATCH");
        tokenComErro.ChamadasAoToken().Count.ShouldBe(1);
        tokenComErro.ChamadasApi().ShouldBeEmpty();
    }

    // Os mesmos limites no cliente do token e no cliente da REST API.
    [Theory]
    [InlineData(SalesforceOptions.ClienteDeToken)]
    [InlineData(nameof(SalesforceClient))]
    public void DeveRepetirDuasVezesEsperarDezSegundosPorTentativaETrintaNoTotal_QuandoMontarOCliente(string cliente)
    {
        using var salesforce = new SalesforceFalso();
        using var host = salesforce.CriarHost();

        var resiliencia = host.Services.GetRequiredService<IOptionsMonitor<HttpStandardResilienceOptions>>().Get($"{cliente}-standard");

        resiliencia.Retry.MaxRetryAttempts.ShouldBe(2);
        resiliencia.AttemptTimeout.Timeout.ShouldBe(TimeSpan.FromSeconds(10));
        resiliencia.TotalRequestTimeout.Timeout.ShouldBe(TimeSpan.FromSeconds(30));
    }

    private sealed record LeadTeste(string Id, string? Name);
}
