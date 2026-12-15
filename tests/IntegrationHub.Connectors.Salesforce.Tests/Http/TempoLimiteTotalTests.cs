using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Connectors.Salesforce.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WireMock.RequestBuilders;

namespace IntegrationHub.Connectors.Salesforce.Tests.Http;

// Numa classe própria porque espera os 30 s de verdade: roda junto com as outras classes.
public sealed class TempoLimiteTotalTests
{
    // Toda tentativa passa dos 10 s; o total de 30 s corta a espera, e o conector desiste com a indisponibilidade.
    [Fact]
    public async Task DeveTraduzirEmIndisponivel_QuandoAConsultaPassarDosTrintaSegundosNoTotal()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Servidor.Given(Request.Create().WithPath(SalesforceFalso.CaminhoDaApi + "query").UsingGet())
            .RespondWith(SalesforceFalso.Json(200, new { totalSize = 0, done = true, records = Array.Empty<object>() })
                .WithDelay(TimeSpan.FromSeconds(40)));
        var logs = new ColetorLogs();
        using var host = salesforce.CriarHost(logs);
        var cliente = host.Services.GetRequiredService<SalesforceClient>();
        var inicio = TimeProvider.System.GetTimestamp();

        var falha = await Should.ThrowAsync<ServiceUnavailableException>(() =>
            cliente.ConsultarAsync<LeadTeste>("SELECT Id, Name FROM Lead LIMIT 1", TestContext.Current.CancellationToken));
        var tempo = TimeProvider.System.GetElapsedTime(inicio);

        falha.Codigo.ShouldBe("comum.salesforce_indisponivel");
        falha.Message.ShouldBe("Não foi possível falar com o Salesforce. Tente de novo em alguns minutos.");
        tempo.ShouldBeInRange(TimeSpan.FromSeconds(29.5), TimeSpan.FromSeconds(33));
        logs.Da<SalesforceIndisponivelHandler>().ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            aviso => aviso.Nivel.ShouldBe(LogLevel.Warning),
            aviso => aviso.Texto.ShouldStartWith("O Salesforce não respondeu ao GET (TimeoutRejectedException)."));
    }

    private sealed record LeadTeste(string Id, string? Name);
}
