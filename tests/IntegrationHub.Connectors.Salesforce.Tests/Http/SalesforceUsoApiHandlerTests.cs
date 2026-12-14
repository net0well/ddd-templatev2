using System.Diagnostics.Metrics;
using System.Net;
using IntegrationHub.Application.Common.Metrics;
using IntegrationHub.Connectors.Salesforce.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Hosting;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

namespace IntegrationHub.Connectors.Salesforce.Tests.Http;

public sealed class SalesforceUsoApiHandlerTests
{
    [Fact]
    public async Task DevePublicarOUsoEOLimite_QuandoARespostaTrouxerSforceLimitInfo()
    {
        using var salesforce = new SalesforceFalso();
        ResponderComUso(salesforce, "query", 200, "api-usage=26/15000");
        using var host = salesforce.CriarHost();
        using var usada = Coletor(host, "integrationhub.salesforce.api_usada");
        using var limite = Coletor(host, "integrationhub.salesforce.api_limite");
        using var cliente = ClienteComUsoApi(host, salesforce);

        using var resposta = await cliente.GetAsync("query?q=SELECT+Id+FROM+Lead+LIMIT+1", TestContext.Current.CancellationToken);

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        usada.GetMeasurementSnapshot().Select(medida => medida.Value).ShouldBe([26L]);
        limite.GetMeasurementSnapshot().Select(medida => medida.Value).ShouldBe([15000L]);
    }

    [Fact]
    public async Task DeveLerSoOUsoDaApi_QuandoOCabecalhoTrouxerOutrosLimites()
    {
        using var salesforce = new SalesforceFalso();
        ResponderComUso(salesforce, "query", 200, "api-usage=27/15000; per-app-api-usage=3/250(appName=IntegrationHub)");
        using var host = salesforce.CriarHost();
        using var usada = Coletor(host, "integrationhub.salesforce.api_usada");
        using var limite = Coletor(host, "integrationhub.salesforce.api_limite");
        using var cliente = ClienteComUsoApi(host, salesforce);

        using var resposta = await cliente.GetAsync("query?q=SELECT+Id+FROM+Lead+LIMIT+1", TestContext.Current.CancellationToken);

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        usada.GetMeasurementSnapshot().Select(medida => medida.Value).ShouldBe([27L]);
        limite.GetMeasurementSnapshot().Select(medida => medida.Value).ShouldBe([15000L]);
    }

    // O 401 vem sem o cabeçalho (gravação da org de dev); os outros trazem texto que não é o api-usage=N/M.
    [Fact]
    public async Task DeveIgnorarSemFalhar_QuandoOCabecalhoFaltarOuVierForaDoFormato()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.Responder("GET", "sem-cabecalho", 401, new[] { new { message = "Session expired or invalid", errorCode = "INVALID_SESSION_ID" } });
        ResponderComUso(salesforce, "letras", 200, "api-usage=abc/15000");
        ResponderComUso(salesforce, "sem-limite", 200, "api-usage=26");
        ResponderComUso(salesforce, "outro-limite", 200, "per-app-api-usage=3/250(appName=IntegrationHub)");
        ResponderComUso(salesforce, "numero-grande", 200, "api-usage=99999999999999999999/15000");
        ResponderComUso(salesforce, "vazio", 200, string.Empty);
        using var host = salesforce.CriarHost();
        using var usada = Coletor(host, "integrationhub.salesforce.api_usada");
        using var limite = Coletor(host, "integrationhub.salesforce.api_limite");
        using var cliente = ClienteComUsoApi(host, salesforce);
        var status = new List<HttpStatusCode>();

        foreach (var caminho in new[] { "sem-cabecalho", "letras", "sem-limite", "outro-limite", "numero-grande", "vazio" })
        {
            using var resposta = await cliente.GetAsync(caminho, TestContext.Current.CancellationToken);
            status.Add(resposta.StatusCode);
        }

        status.ShouldBe([HttpStatusCode.Unauthorized, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK]);
        usada.GetMeasurementSnapshot().ShouldBeEmpty();
        limite.GetMeasurementSnapshot().ShouldBeEmpty();
    }

    private static void ResponderComUso(SalesforceFalso salesforce, string caminho, int status, string uso) =>
        salesforce.Servidor.Given(Request.Create().WithPath(SalesforceFalso.CaminhoDaApi + caminho).UsingGet())
            .RespondWith(Response.Create().WithStatusCode(status).WithHeader("Sforce-Limit-Info", uso)
                .WithHeader("Content-Type", "application/json").WithBody("""{"totalSize":0,"done":true,"records":[]}"""));

    private static MetricCollector<long> Coletor(IHost host, string instrumento) =>
        new(host.Services.GetRequiredService<IMeterFactory>(), IntegrationHubMetrics.Nome, instrumento);

    private static HttpClient ClienteComUsoApi(IHost host, SalesforceFalso salesforce)
    {
        var usoApi = ActivatorUtilities.CreateInstance<SalesforceUsoApiHandler>(host.Services);
        usoApi.InnerHandler = new HttpClientHandler();

        return new HttpClient(usoApi) { BaseAddress = new Uri(salesforce.Url + SalesforceFalso.CaminhoDaApi) };
    }
}
