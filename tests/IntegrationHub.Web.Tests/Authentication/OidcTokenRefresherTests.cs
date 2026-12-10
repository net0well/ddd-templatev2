using IntegrationHub.Web.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace IntegrationHub.Web.Tests.Authentication;

public sealed class OidcTokenRefresherTests(Infraestrutura infraestrutura)
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DeveDevolverOsTokensNovos_QuandoOKeycloakAceitarORefreshToken()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", "id-token-novo", 300);
        await using var host = await WebTeste.IniciarAsync(infraestrutura, keycloak, new FakeTimeProvider(Agora));

        var renovacao = await host.Services.GetRequiredService<OidcTokenRefresher>()
            .RenovarAsync("refresh-token-atual", TestContext.Current.CancellationToken);

        renovacao.ShouldBe(new ResultadoRenovacao(
            SituacaoRenovacao.Renovada, new OidcTokens("access-token-novo", "refresh-token-novo", "id-token-novo", Agora.AddSeconds(300))));
    }

    [Fact]
    public async Task DeveDevolverNulo_QuandoOKeycloakRecusarARenovacao()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.RecusarOToken();
        await using var host = await WebTeste.IniciarAsync(infraestrutura, keycloak, new FakeTimeProvider(Agora));

        var renovacao = await host.Services.GetRequiredService<OidcTokenRefresher>()
            .RenovarAsync("refresh-token-vencido", TestContext.Current.CancellationToken);

        renovacao.ShouldBe(new ResultadoRenovacao(SituacaoRenovacao.Recusada, null));
        keycloak.ChamadasAoToken().ShouldHaveSingleItem()["refresh_token"].ShouldBe("refresh-token-vencido");
    }

    [Fact]
    public async Task DeveEnviarOClientSecretEORefreshTokenNoCorpo_QuandoRenovar()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", "id-token-novo", 300);
        await using var host = await WebTeste.IniciarAsync(infraestrutura, keycloak, new FakeTimeProvider(Agora));

        await host.Services.GetRequiredService<OidcTokenRefresher>().RenovarAsync("refresh-token-atual", TestContext.Current.CancellationToken);

        var corpo = keycloak.ChamadasAoToken().ShouldHaveSingleItem();
        corpo["grant_type"].ShouldBe("refresh_token");
        corpo["refresh_token"].ShouldBe("refresh-token-atual");
        corpo["client_id"].ShouldBe("integrationhub-web");
        corpo["client_secret"].ShouldBe("segredo-de-teste");
    }
}
