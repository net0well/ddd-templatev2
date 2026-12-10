using System.Globalization;
using Alba;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Web.Tests.Authentication;

public sealed class ValidadorDaSessaoTests(Infraestrutura infraestrutura)
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DeveRenovarOToken_QuandoFaltaremMenosDe60Segundos()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", "id-token-novo", 300);
        await using var host = await WebDeTeste.IniciarAsync(infraestrutura, keycloak, new FakeTimeProvider(Agora));
        var quaseVencida = SessaoDeTeste.Cookie(host, "admin.teste", SessaoDeTeste.SoHubAdmin, TimeSpan.FromSeconds(59), "refresh-token-atual");
        var vencida = SessaoDeTeste.Cookie(host, "admin.teste", SessaoDeTeste.SoHubAdmin, TimeSpan.FromSeconds(-10), "refresh-token-vencido");

        var comQuaseVencida = await AbrirARestAsync(host, quaseVencida, 200);
        var comVencida = await AbrirARestAsync(host, vencida, 200);

        foreach (var resultado in new[] { comQuaseVencida, comVencida })
        {
            var renovada = SessaoGravada(host, resultado).ShouldNotBeNull();
            renovada.Properties.GetTokenValue("access_token").ShouldBe("access-token-novo");
            renovada.Properties.GetTokenValue("refresh_token").ShouldBe("refresh-token-novo");
            renovada.Properties.GetTokenValue("id_token").ShouldBe("id-token-novo");
            renovada.Properties.GetTokenValue("expires_at").ShouldBe(Agora.AddSeconds(300).ToString("o", CultureInfo.InvariantCulture));
            renovada.Principal.Identity?.Name.ShouldBe("admin.teste");
            renovada.Principal.IsInRole("hub.admin").ShouldBeTrue();
        }
        keycloak.ChamadasAoToken().Select(corpo => corpo["refresh_token"]).ShouldBe(["refresh-token-atual", "refresh-token-vencido"]);
    }

    [Fact]
    public async Task DeveRejeitarASessao_QuandoOKeycloakRecusarARenovacao()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.RecusarOToken();
        await using var host = await WebDeTeste.IniciarAsync(infraestrutura, keycloak, new FakeTimeProvider(Agora));
        var sessao = SessaoDeTeste.Cookie(host, "admin.teste", SessaoDeTeste.SoHubAdmin, TimeSpan.FromSeconds(30), "refresh-token-recusado");

        var resultado = await AbrirARestAsync(host, sessao, 302);

        new Uri(resultado.Context.Response.Headers.Location.ToString()).GetLeftPart(UriPartial.Path).ShouldBe(keycloak.EnderecoDeAutorizacao);
        var cookieApagado = CookieDaSessao(host, resultado).ShouldNotBeNull();
        cookieApagado.Value.ToString().ShouldBeEmpty();
        cookieApagado.Expires.ShouldNotBeNull().ShouldBeLessThan(Agora);
        keycloak.ChamadasAoToken().ShouldHaveSingleItem()["refresh_token"].ShouldBe("refresh-token-recusado");
    }

    [Fact]
    public async Task DeveManterOTokenSemChamarOKeycloak_QuandoFaltarem60SegundosOuMais()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", "id-token-novo", 300);
        await using var host = await WebDeTeste.IniciarAsync(infraestrutura, keycloak, new FakeTimeProvider(Agora));
        var noLimite = SessaoDeTeste.Cookie(host, "admin.teste", SessaoDeTeste.SoHubAdmin, TimeSpan.FromSeconds(60), "refresh-token-atual");
        var longe = SessaoDeTeste.Cookie(host, "admin.teste", SessaoDeTeste.SoHubAdmin, TimeSpan.FromMinutes(5), "refresh-token-atual");

        var comNoLimite = await AbrirARestAsync(host, noLimite, 200);
        var comLonge = await AbrirARestAsync(host, longe, 200);

        CookieDaSessao(host, comNoLimite).ShouldBeNull();
        CookieDaSessao(host, comLonge).ShouldBeNull();
        keycloak.ChamadasAoToken().ShouldBeEmpty();
    }

    private static Task<IScenarioResult> AbrirARestAsync(IAlbaHost host, string sessao, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Get.Url("/rest");
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.StatusCodeShouldBe(status);
        });

    private static SetCookieHeaderValue? CookieDaSessao(IAlbaHost host, IScenarioResult resultado) =>
        SetCookieHeaderValue.ParseList(resultado.Context.Response.Headers.SetCookie)
            .SingleOrDefault(cookie => cookie.Name.ToString() == OpcoesDoCookie(host).Cookie.Name);

    private static AuthenticationTicket? SessaoGravada(IAlbaHost host, IScenarioResult resultado) =>
        CookieDaSessao(host, resultado) is { } cookie ? OpcoesDoCookie(host).TicketDataFormat.Unprotect(cookie.Value.ToString()) : null;

    private static CookieAuthenticationOptions OpcoesDoCookie(IAlbaHost host) =>
        host.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);
}
