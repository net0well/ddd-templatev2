using System.Globalization;
using System.Text.RegularExpressions;
using IntegrationHub.Application.Common.Metrics;

namespace IntegrationHub.Connectors.Salesforce.Http;

// Publica o uso da API que o Salesforce informa em cada resposta (Sforce-Limit-Info: api-usage=26/15000). Resposta sem o
// cabeçalho, como o 401, ou com outro formato não muda as métricas.
public sealed partial class SalesforceUsoApiHandler(IIntegrationHubMetrics metricas) : DelegatingHandler
{
    private const string Cabecalho = "Sforce-Limit-Info";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var resposta = await base.SendAsync(request, cancellationToken);
        if (resposta.Headers.TryGetValues(Cabecalho, out var valores)
            && UsoApi().Match(string.Join(';', valores)) is { Success: true } uso
            && long.TryParse(uso.Groups["usada"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var usada)
            && long.TryParse(uso.Groups["limite"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var limite))
            metricas.RegistrarUsoApiSalesforce(usada, limite);

        return resposta;
    }

    // O item api-usage pode vir sozinho ou junto de outros limites, separados por ";".
    [GeneratedRegex(@"(?:^|;)\s*api-usage=(?<usada>\d+)/(?<limite>\d+)\s*(?:;|$)", RegexOptions.CultureInvariant)]
    private static partial Regex UsoApi();
}
