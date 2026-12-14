using System.Net.Http.Json;
using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Identity.ExternalModels;
using IntegrationHub.Identity.Options;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Identity.Authentication;

public sealed class KeycloakTokenProvider(
    IHttpClientFactory fabricaHttp,
    HybridCache cache,
    IOptions<KeycloakOptions> opcoes) : IKeycloakTokenProvider, IInjectSingleton
{
    private const string ChaveCache = "keycloak:token";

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
        var cliente = fabricaHttp.CreateClient(KeycloakOptions.ClienteDeToken);
        using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = opcoes.Value.ClientId,
            ["client_secret"] = opcoes.Value.ClientSecret,
            ["scope"] = "kc-admin-api"
        });

        using var resposta = await cliente.PostAsync(
            $"realms/{Uri.EscapeDataString(opcoes.Value.Realm)}/protocol/openid-connect/token", formulario, cancellationToken);

        // Erro de servidor é o Keycloak indisponível; outra resposta fora de 2xx é a credencial recusada. O corpo fica de fora.
        if ((int)resposta.StatusCode >= 500)
            resposta.EnsureSuccessStatusCode();
        if (!resposta.IsSuccessStatusCode)
            throw new InvalidOperationException(
                $"O Keycloak recusou a credencial da gestão de usuários (status {(int)resposta.StatusCode}).");

        var token = await resposta.Content.ReadFromJsonAsync<TokenResposta>(cancellationToken);
        return token?.AccessToken ?? throw new InvalidOperationException("O Keycloak não devolveu o token de acesso.");
    }
}
