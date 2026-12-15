using System.Net.Http.Json;
using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Application.Common.Metrics;
using IntegrationHub.Connectors.Salesforce.ExternalModels;
using IntegrationHub.Connectors.Salesforce.Options;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Connectors.Salesforce.Authentication;

public sealed class SalesforceTokenProvider(
    IHttpClientFactory fabricaHttp,
    HybridCache cache,
    IOptions<SalesforceOptions> opcoes,
    IIntegrationHubMetrics metricas,
    ILogger<SalesforceTokenProvider> logger) : ISalesforceTokenProvider, IInjectSingleton
{
    private const string ChaveCache = "salesforce:token";

    // Chamadas simultâneas com o cache vazio esperam o mesmo pedido de token.
    public ValueTask<string> ObterAsync(CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(
            ChaveCache,
            PedirTokenAsync,
            new HybridCacheEntryOptions
            {
                Expiration = opcoes.Value.DuracaoDoToken,
                LocalCacheExpiration = opcoes.Value.DuracaoDoToken,
                // O token nunca vai para um cache distribuído, mesmo que um seja registrado no futuro.
                Flags = HybridCacheEntryFlags.DisableDistributedCache
            },
            cancellationToken: cancellationToken);

    public ValueTask DescartarAsync(CancellationToken cancellationToken) =>
        cache.RemoveAsync(ChaveCache, cancellationToken);

    private async ValueTask<string> PedirTokenAsync(CancellationToken cancellationToken)
    {
        var cliente = fabricaHttp.CreateClient(SalesforceOptions.ClienteDeToken);
        using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = opcoes.Value.ClientId,
            ["client_secret"] = opcoes.Value.ClientSecret
        });

        metricas.RegistrarTokenSalesforce();
        using var resposta = await cliente.PostAsync("services/oauth2/token", formulario, cancellationToken);

        // Erro de servidor é o Salesforce indisponível; outra resposta fora de 2xx é a credencial recusada. O corpo fica de fora.
        if ((int)resposta.StatusCode >= 500)
            resposta.EnsureSuccessStatusCode();
        if (!resposta.IsSuccessStatusCode)
            throw new InvalidOperationException($"O Salesforce recusou a credencial do conector (status {(int)resposta.StatusCode}).");

        var token = await resposta.Content.ReadFromJsonAsync<TokenResposta>(cancellationToken);
        if (token?.AccessToken is not { Length: > 0 } accessToken)
            throw new InvalidOperationException("O Salesforce não devolveu o token de acesso.");

        logger.LogInformation("Token do Salesforce obtido.");
        return accessToken;
    }
}
