using IntegrationHub.Web.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace IntegrationHub.Web.Tests.Authentication;

public sealed class RenovadorDeTokensTests(Infraestrutura infraestrutura)
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DeveDevolverOsTokensNovos_QuandoOKeycloakAceitarORefreshToken()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", "id-token-novo", 300);
        await using var host = await WebDeTeste.IniciarAsync(infraestrutura, keycloak, new FakeTimeProvider(Agora));

        var tokens = await host.Services.GetRequiredService<RenovadorDeTokens>()
            .RenovarAsync("refresh-token-atual", TestContext.Current.CancellationToken);

        tokens.ShouldBe(new TokensRenovados("access-token-novo", "refresh-token-novo", "id-token-novo", Agora.AddSeconds(300)));
    }

    [Fact]
    public async Task DeveDevolverNulo_QuandoOKeycloakRecusarARenovacao()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.RecusarOToken();
        await using var host = await WebDeTeste.IniciarAsync(infraestrutura, keycloak, new FakeTimeProvider(Agora));

        var tokens = await host.Services.GetRequiredService<RenovadorDeTokens>()
            .RenovarAsync("refresh-token-vencido", TestContext.Current.CancellationToken);

        tokens.ShouldBeNull();
        keycloak.ChamadasAoToken().ShouldHaveSingleItem()["refresh_token"].ShouldBe("refresh-token-vencido");
    }

    [Fact]
    public async Task DeveEnviarOClientSecretEORefreshTokenNoCorpo_QuandoRenovar()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", "id-token-novo", 300);
        await using var host = await WebDeTeste.IniciarAsync(infraestrutura, keycloak, new FakeTimeProvider(Agora));

        await host.Services.GetRequiredService<RenovadorDeTokens>().RenovarAsync("refresh-token-atual", TestContext.Current.CancellationToken);

        var corpo = keycloak.ChamadasAoToken().ShouldHaveSingleItem();
        corpo["grant_type"].ShouldBe("refresh_token");
        corpo["refresh_token"].ShouldBe("refresh-token-atual");
        corpo["client_id"].ShouldBe("integrationhub-web");
        corpo["client_secret"].ShouldBe("segredo-de-teste");
    }
}
