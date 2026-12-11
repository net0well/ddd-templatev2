using IntegrationHub.Identity.Authentication;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Identity.Tests.Authentication;

public sealed class KeycloakTokenProviderTests
{
    private static readonly Dictionary<string, string> PedidoEsperado = new()
    {
        ["grant_type"] = "client_credentials",
        ["client_id"] = "integrationhub-gestao-usuarios",
        ["client_secret"] = KeycloakFalso.ClientSecret,
        ["scope"] = "kc-admin-api"
    };

    [Fact]
    public async Task DevePedirUmTokenSo_QuandoObterTresVezesSeguidas()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("token-de-teste");
        using var host = keycloak.CriarHost();
        var tokens = host.Services.GetRequiredService<IKeycloakTokenProvider>();

        var primeiro = await tokens.ObterAsync(TestContext.Current.CancellationToken);
        var segundo = await tokens.ObterAsync(TestContext.Current.CancellationToken);
        var terceiro = await tokens.ObterAsync(TestContext.Current.CancellationToken);

        new[] { primeiro, segundo, terceiro }.ShouldAllBe(token => token == "token-de-teste");
        keycloak.ChamadasAoToken().ShouldHaveSingleItem().ShouldBe(PedidoEsperado, ignoreOrder: true);
    }

    [Fact]
    public async Task DevePedirUmTokenSo_QuandoDezChamadasSimultaneasEncontraremOCacheVazio()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("token-de-teste", espera: TimeSpan.FromMilliseconds(300));
        using var host = keycloak.CriarHost();
        var tokens = host.Services.GetRequiredService<IKeycloakTokenProvider>();

        var obtidos = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => tokens.ObterAsync(TestContext.Current.CancellationToken).AsTask()));

        obtidos.Length.ShouldBe(10);
        obtidos.ShouldAllBe(token => token == "token-de-teste");
        keycloak.ChamadasAoToken().ShouldHaveSingleItem().ShouldBe(PedidoEsperado, ignoreOrder: true);
    }

    [Fact]
    public async Task DeveRecusarSemOCorpoDaResposta_QuandoOKeycloakRecusarACredencial()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoTokenComStatus(401, new { error = "unauthorized_client", error_description = "Invalid client or Invalid client credentials" });
        using var host = keycloak.CriarHost();
        var tokens = host.Services.GetRequiredService<IKeycloakTokenProvider>();

        var falha = await Should.ThrowAsync<InvalidOperationException>(() => tokens.ObterAsync(TestContext.Current.CancellationToken).AsTask());

        falha.Message.ShouldBe("O Keycloak recusou a credencial da gestão de usuários (status 401).");
        falha.ToString().ShouldNotContain("unauthorized_client");
        falha.ToString().ShouldNotContain("Invalid client");
        falha.ToString().ShouldNotContain(KeycloakFalso.ClientSecret);
    }
}
