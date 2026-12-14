using IntegrationHub.Bff.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace IntegrationHub.Bff.Tests.Authentication;

public sealed class OidcTokenRefresherTests(Infraestrutura infraestrutura)
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DeveDevolverOsTokensNovos_QuandoOKeycloakAceitarORefreshToken()
    {
        using var keycloak = new KeycloakFalso();
        var idTokenNovo = keycloak.CriarIdToken("admin.teste", SessaoTeste.PapeisAdmin);
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", idTokenNovo, 300);
        await using var host = await BffTeste.IniciarAsync(infraestrutura, keycloak, new FakeTimeProvider(Agora));

        var renovacao = await host.Services.GetRequiredService<OidcTokenRefresher>()
            .RenovarAsync("refresh-token-atual", TestContext.Current.CancellationToken);

        renovacao.Situacao.ShouldBe(SituacaoRenovacao.Renovada);
        renovacao.Tokens.ShouldBe(new OidcTokens("access-token-novo", "refresh-token-novo", idTokenNovo, Agora.AddSeconds(300)));
        // A identidade vem do id token validado, com os papéis do realm_access.roles.
        var identidade = renovacao.Identidade.ShouldNotBeNull();
        identidade.IsAuthenticated.ShouldBeTrue();
        identidade.Name.ShouldBe("admin.teste");
        identidade.FindAll(KeycloakRolesClaims.ClaimDoPapel).Select(papel => papel.Value).ShouldBe(SessaoTeste.PapeisAdmin);
    }

    [Fact]
    public async Task DeveDevolverNulo_QuandoOKeycloakRecusarARenovacao()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.RecusarOToken();
        await using var host = await BffTeste.IniciarAsync(infraestrutura, keycloak, new FakeTimeProvider(Agora));

        var renovacao = await host.Services.GetRequiredService<OidcTokenRefresher>()
            .RenovarAsync("refresh-token-vencido", TestContext.Current.CancellationToken);

        renovacao.ShouldBe(new ResultadoRenovacao(SituacaoRenovacao.Recusada, null));
        keycloak.ChamadasAoToken().ShouldHaveSingleItem()["refresh_token"].ShouldBe("refresh-token-vencido");
    }

    [Fact]
    public async Task DeveEnviarOClientSecretEORefreshTokenNoCorpo_QuandoRenovar()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", keycloak.CriarIdToken("admin.teste", SessaoTeste.PapeisAdmin), 300);
        await using var host = await BffTeste.IniciarAsync(infraestrutura, keycloak, new FakeTimeProvider(Agora));

        await host.Services.GetRequiredService<OidcTokenRefresher>().RenovarAsync("refresh-token-atual", TestContext.Current.CancellationToken);

        var corpo = keycloak.ChamadasAoToken().ShouldHaveSingleItem();
        corpo["grant_type"].ShouldBe("refresh_token");
        corpo["refresh_token"].ShouldBe("refresh-token-atual");
        corpo["client_id"].ShouldBe("integrationhub-web");
        corpo["client_secret"].ShouldBe("segredo-de-teste");
    }
}
