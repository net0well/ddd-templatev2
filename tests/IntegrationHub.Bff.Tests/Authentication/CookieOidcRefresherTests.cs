using System.Globalization;
using System.Text.Json;
using Alba;
using IntegrationHub.Bff.Tests.Swagger;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Bff.Tests.Authentication;

public sealed class CookieOidcRefresherTests(Infraestrutura infraestrutura)
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DeveRenovarOToken_QuandoFaltaremMenosDe60Segundos()
    {
        using var keycloak = new KeycloakFalso();
        var idTokenNovo = keycloak.CriarIdToken("admin.teste", SessaoTeste.PapeisAdmin);
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", idTokenNovo, 300);
        await using var host = await BffTeste.IniciarAsync(infraestrutura, keycloak, new FakeTimeProvider(Agora));
        var quaseVencida = SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin, TimeSpan.FromSeconds(59), "refresh-token-atual");
        var vencida = SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin, TimeSpan.FromSeconds(-10), "refresh-token-vencido");

        var comQuaseVencida = await AbrirARestAsync(host, quaseVencida, 200);
        var comVencida = await AbrirARestAsync(host, vencida, 200);

        foreach (var resultado in new[] { comQuaseVencida, comVencida })
        {
            var renovada = SessaoGravada(host, resultado).ShouldNotBeNull();
            renovada.Properties.GetTokenValue("access_token").ShouldBe("access-token-novo");
            renovada.Properties.GetTokenValue("refresh_token").ShouldBe("refresh-token-novo");
            renovada.Properties.GetTokenValue("id_token").ShouldBe(idTokenNovo);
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
        await using var host = await BffTeste.IniciarAsync(infraestrutura, keycloak, new FakeTimeProvider(Agora));
        var sessao = SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin, TimeSpan.FromSeconds(30), "refresh-token-recusado");

        var resultado = await AbrirARestAsync(host, sessao, 302);

        new Uri(resultado.Context.Response.Headers.Location.ToString()).GetLeftPart(UriPartial.Path).ShouldBe(keycloak.EnderecoDeAutorizacao);
        var cookieApagado = CookieDaSessao(host, resultado).ShouldNotBeNull();
        cookieApagado.Value.ToString().ShouldBeEmpty();
        cookieApagado.Expires.ShouldNotBeNull().ShouldBeLessThan(Agora);
        keycloak.ChamadasAoToken().ShouldHaveSingleItem()["refresh_token"].ShouldBe("refresh-token-recusado");
    }

    [Fact]
    public async Task DeveManterASessao_QuandoOKeycloakResponderErroDeServidor()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoTokenComStatus(503);
        await using var host = await BffTeste.IniciarAsync(infraestrutura, keycloak, new FakeTimeProvider(Agora));
        var sessao = SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin, TimeSpan.FromSeconds(30), "refresh-token-atual");

        var comErroDeServidor = await AbrirARestAsync(host, sessao, 200);
        keycloak.ResponderAoTokenComStatus(401);
        var comRecusa401 = await AbrirARestAsync(host, sessao, 302);
        keycloak.RecusarOToken();
        var comRecusa400 = await AbrirARestAsync(host, sessao, 302);

        // Sem renovar e sem apagar: o cookie da sessão nem volta na resposta, e o usuário segue com os papéis.
        CookieDaSessao(host, comErroDeServidor).ShouldBeNull();
        comErroDeServidor.Context.User.Identity?.Name.ShouldBe("admin.teste");
        comErroDeServidor.Context.User.IsInRole("hub.admin").ShouldBeTrue();
        foreach (var recusa in new[] { comRecusa401, comRecusa400 })
        {
            new Uri(recusa.Context.Response.Headers.Location.ToString()).GetLeftPart(UriPartial.Path).ShouldBe(keycloak.EnderecoDeAutorizacao);
            var cookieApagado = CookieDaSessao(host, recusa).ShouldNotBeNull();
            cookieApagado.Value.ToString().ShouldBeEmpty();
            cookieApagado.Expires.ShouldNotBeNull().ShouldBeLessThan(Agora);
        }
        keycloak.ChamadasAoToken().ShouldNotBeEmpty();
        keycloak.ChamadasAoToken().ShouldAllBe(corpo => corpo["refresh_token"] == "refresh-token-atual");
    }

    [Fact]
    public async Task DeveManterOTokenSemChamarOKeycloak_QuandoFaltarem60SegundosOuMais()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", keycloak.CriarIdToken("admin.teste", SessaoTeste.PapeisAdmin), 300);
        await using var host = await BffTeste.IniciarAsync(infraestrutura, keycloak, new FakeTimeProvider(Agora));
        var noLimite = SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin, TimeSpan.FromSeconds(60), "refresh-token-atual");
        var longe = SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin, TimeSpan.FromMinutes(5), "refresh-token-atual");

        var comNoLimite = await AbrirARestAsync(host, noLimite, 200);
        var comLonge = await AbrirARestAsync(host, longe, 200);

        CookieDaSessao(host, comNoLimite).ShouldBeNull();
        CookieDaSessao(host, comLonge).ShouldBeNull();
        keycloak.ChamadasAoToken().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveTrocarOsPapeisDaSessao_QuandoOKeycloakTirarOHubAdminNaRenovacao()
    {
        using var keycloak = new KeycloakFalso();
        using var api = new ApiFalsa(200, "{}");
        var relogio = new FakeTimeProvider(Agora);
        await using var host = await IniciarAsync(keycloak, api, relogio);
        var sessao = SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin);
        // O access token do login vence em 5 min: a 30 s do fim, cada requisição com o mesmo cookie renova.
        relogio.Advance(TimeSpan.FromSeconds(270));

        keycloak.ResponderAoToken("access-token-com-o-papel", "refresh-token-novo", keycloak.CriarIdToken("admin.teste", SessaoTeste.PapeisAdmin), 300);
        var repasseComOPapel = await RepassarAsync(host, sessao, 200);
        var sessaoComOPapel = await PedirASessaoAsync(host, sessao);
        keycloak.ResponderAoToken("access-token-sem-o-papel", "refresh-token-novo", keycloak.CriarIdToken("admin.teste", SessaoTeste.SemPapelHub), 300);
        var repasseSemOPapel = await RepassarAsync(host, sessao, 403);
        var sessaoSemOPapel = await PedirASessaoAsync(host, sessao);

        SessaoGravada(host, repasseComOPapel).ShouldNotBeNull().Principal.IsInRole("hub.admin").ShouldBeTrue();
        SessaoGravada(host, sessaoComOPapel).ShouldNotBeNull().Principal.IsInRole("hub.admin").ShouldBeTrue();
        // O cookie regravado sai com os papéis do id token renovado.
        var semOPapel = SessaoGravada(host, repasseSemOPapel).ShouldNotBeNull();
        semOPapel.Principal.Identity?.Name.ShouldBe("admin.teste");
        semOPapel.Principal.IsInRole("hub.admin").ShouldBeFalse();
        semOPapel.Principal.IsInRole("hub.analista").ShouldBeFalse();
        semOPapel.Principal.IsInRole("default-roles-integrationhub").ShouldBeTrue();
        repasseSemOPapel.Context.Response.Headers.Location.ToString().ShouldBeEmpty();
        // O app recebe os papéis renovados: sem o hub.admin, ele mostra o acesso negado.
        (await PapeisAsync(sessaoComOPapel)).ShouldBe(["hub.admin", "hub.analista"]);
        (await PapeisAsync(sessaoSemOPapel)).ShouldBe(["default-roles-integrationhub"]);
        // Só o repasse com o papel chegou à Api; sem o papel, nenhuma chamada passou.
        api.Chamadas.Select(chamada => chamada.Headers!["Authorization"].ShouldHaveSingleItem())
            .ShouldBe(["Bearer access-token-com-o-papel"]);
    }

    [Fact]
    public async Task DeveManterASessaoSemChamarAApi_QuandoOKeycloakNaoResponderNaRenovacao()
    {
        using var keycloak = new KeycloakFalso();
        using var api = new ApiFalsa(200, "{}");
        var relogio = new FakeTimeProvider(Agora);
        // O BFF espera o Keycloak por 10 s; no teste, por 1 s.
        await using var host = await IniciarAsync(keycloak, api, relogio, esperaDoKeycloak: TimeSpan.FromSeconds(1));
        var sessao = SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin);
        relogio.Advance(TimeSpan.FromSeconds(270));

        keycloak.NaoResponderAoToken(TimeSpan.FromSeconds(3));
        var semResposta = await RepassarAsync(host, sessao, 500);
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", keycloak.CriarIdToken("admin.teste", SessaoTeste.PapeisAdmin), 300);
        var deVolta = await RepassarAsync(host, sessao, 200);

        // Sem resposta do Keycloak, o repasse falha antes da Api (o app mostra a Api indisponível) e o cookie fica.
        CookieDaSessao(host, semResposta).ShouldBeNull();
        semResposta.Context.Response.Headers.Location.ToString().ShouldBeEmpty();
        // Com o Keycloak de volta, o mesmo cookie renova e o repasse passa com o token novo.
        var renovada = SessaoGravada(host, deVolta).ShouldNotBeNull();
        renovada.Properties.GetTokenValue("access_token").ShouldBe("access-token-novo");
        renovada.Principal.IsInRole("hub.admin").ShouldBeTrue();
        api.Chamadas.Select(chamada => chamada.Headers!["Authorization"].ShouldHaveSingleItem())
            .ShouldBe(["Bearer access-token-novo"]);
    }

    [Theory]
    [InlineData("assinado por outra chave")]
    [InlineData("para outro client")]
    [InlineData("ausente")]
    public async Task DeveEncerrarASessao_QuandoOIdTokenRenovadoForInvalido(string idToken)
    {
        using var keycloak = new KeycloakFalso();
        using var api = new ApiFalsa(200, "{}");
        var relogio = new FakeTimeProvider(Agora);
        await using var host = await IniciarAsync(keycloak, api, relogio);
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", IdTokenInvalido(keycloak, idToken), 300);
        var sessao = SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin);
        relogio.Advance(TimeSpan.FromSeconds(270));

        var repasse = await RepassarAsync(host, sessao, 401);
        var pagina = await AbrirARestAsync(host, sessao, 302);

        repasse.Context.Response.Headers.Location.ToString().ShouldBeEmpty();
        new Uri(pagina.Context.Response.Headers.Location.ToString()).GetLeftPart(UriPartial.Path).ShouldBe(keycloak.EnderecoDeAutorizacao);
        foreach (var resultado in new[] { repasse, pagina })
        {
            var cookieApagado = CookieDaSessao(host, resultado).ShouldNotBeNull();
            cookieApagado.Value.ToString().ShouldBeEmpty();
            cookieApagado.Expires.ShouldNotBeNull().ShouldBeLessThan(Agora);
        }
        api.Chamadas.ShouldBeEmpty();
        keycloak.ChamadasAoToken().Count.ShouldBe(2);
    }

    [Fact]
    public async Task DeveEncerrarASessao_QuandoOSubDoIdTokenRenovadoMudar()
    {
        using var keycloak = new KeycloakFalso();
        using var api = new ApiFalsa(200, "{}");
        var relogio = new FakeTimeProvider(Agora);
        await using var host = await IniciarAsync(keycloak, api, relogio);
        // Id token válido (assinado, emissor e audiência certos), mas de outro usuário.
        keycloak.ResponderAoToken("access-token-de-outro", "refresh-token-de-outro", keycloak.CriarIdToken("outro.usuario", SessaoTeste.PapeisAdmin), 300);
        var sessao = SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin);
        relogio.Advance(TimeSpan.FromSeconds(270));

        var repasse = await RepassarAsync(host, sessao, 401);
        var dadosDaSessao = await host.Scenario(cenario =>
        {
            cenario.Get.Url("/bff/sessao");
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.StatusCodeShouldBe(401);
        });
        var pagina = await AbrirARestAsync(host, sessao, 302);

        repasse.Context.Response.Headers.Location.ToString().ShouldBeEmpty();
        (await dadosDaSessao.ReadAsTextAsync()).ShouldNotContain("outro.usuario");
        new Uri(pagina.Context.Response.Headers.Location.ToString()).GetLeftPart(UriPartial.Path).ShouldBe(keycloak.EnderecoDeAutorizacao);
        foreach (var resultado in new[] { repasse, dadosDaSessao, pagina })
        {
            var cookieApagado = CookieDaSessao(host, resultado).ShouldNotBeNull();
            cookieApagado.Value.ToString().ShouldBeEmpty();
            cookieApagado.Expires.ShouldNotBeNull().ShouldBeLessThan(Agora);
        }
        api.Chamadas.ShouldBeEmpty();
        keycloak.ChamadasAoToken().Count.ShouldBe(3);
    }

    private static string? IdTokenInvalido(KeycloakFalso keycloak, string caso) => caso switch
    {
        "assinado por outra chave" => keycloak.CriarIdTokenDeOutraChave("admin.teste", SessaoTeste.PapeisAdmin),
        "para outro client" => keycloak.CriarIdToken("admin.teste", SessaoTeste.PapeisAdmin, audiencia: "outro-client"),
        "ausente" => null,
        _ => throw new ArgumentOutOfRangeException(nameof(caso), caso, "Caso de teste desconhecido."),
    };

    private Task<IAlbaHost> IniciarAsync(KeycloakFalso keycloak, ApiFalsa api, TimeProvider relogio, TimeSpan? esperaDoKeycloak = null) =>
        BffTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseSetting("Autenticacao:Authority", keycloak.Authority);
            builder.UseSetting("Api:UrlBase", api.Url);
            builder.ConfigureTestServices(servicos =>
            {
                servicos.AddSingleton(relogio);
                if (esperaDoKeycloak is { } espera)
                    servicos.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, opcoes => opcoes.BackchannelTimeout = espera);
            });
        });

    // Como a tela do Swagger chama a Api pelo repasse: com o cookie da sessão e o X-CSRF.
    private static Task<IScenarioResult> RepassarAsync(IAlbaHost host, string sessao, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Get.Url("/api/v1/status");
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.WithRequestHeader("X-CSRF", "1");
            cenario.StatusCodeShouldBe(status);
        });

    // Como o app pede os dados da sessão.
    private static Task<IScenarioResult> PedirASessaoAsync(IAlbaHost host, string sessao) =>
        host.Scenario(cenario =>
        {
            cenario.Get.Url("/bff/sessao");
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.StatusCodeShouldBe(200);
        });

    private static async Task<List<string?>> PapeisAsync(IScenarioResult resultado)
    {
        using var json = JsonDocument.Parse(await resultado.ReadAsTextAsync());

        return json.RootElement.GetProperty("papeis").EnumerateArray().Select(papel => papel.GetString()).ToList();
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
