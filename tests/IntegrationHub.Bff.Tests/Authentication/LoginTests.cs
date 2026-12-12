using System.Net;
using Alba;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Bff.Tests.Authentication;

public sealed class LoginTests(Infraestrutura infraestrutura, BffTeste bff) : IClassFixture<BffTeste>
{
    [Fact]
    public async Task DeveRedirecionarParaOKeycloakComPkce_QuandoAbrirUmaPaginaSemSessao()
    {
        var resultado = await bff.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/rest");
            cenario.StatusCodeShouldBe(302);
        });

        var destino = new Uri(resultado.Context.Response.Headers.Location.ToString());
        var parametros = QueryHelpers.ParseQuery(destino.Query);
        destino.GetLeftPart(UriPartial.Path).ShouldBe(infraestrutura.Keycloak.EnderecoDeAutorizacao);
        parametros["client_id"].ToString().ShouldBe("integrationhub-web");
        parametros["response_type"].ToString().ShouldBe("code");
        parametros["code_challenge"].ToString().ShouldNotBeNullOrWhiteSpace();
        parametros["code_challenge_method"].ToString().ShouldBe("S256");
        parametros["scope"].ToString().Split(' ').ShouldContain("openid");
        parametros["scope"].ToString().Split(' ').ShouldNotContain("offline_access");
        parametros["redirect_uri"].ToString().ShouldEndWith("/signin-oidc");
    }

    [Fact]
    public async Task DeveUsarCookieHttpOnlySecureLax_QuandoConfigurarASessao()
    {
        using var keycloak = new KeycloakFalso();
        await using var host = await IniciarAsync(keycloak);

        var login = await EntrarAsync(host, keycloak, "admin.teste", SessaoTeste.PapeisAdmin);

        var sessao = CookiesDaSessao(host, login);
        sessao.ShouldNotBeEmpty();
        sessao.ShouldAllBe(cookie => cookie.HttpOnly && cookie.Secure && cookie.SameSite == SameSiteMode.Lax);
    }

    [Fact]
    public async Task DeveVoltarAPaginaPedidaComOsPapeisDoIdToken_QuandoOLoginTerminar()
    {
        using var keycloak = new KeycloakFalso();
        await using var host = await IniciarAsync(keycloak);
        var login = await EntrarAsync(host, keycloak, "admin.teste", SessaoTeste.PapeisAdmin);

        var pagina = await host.Scenario(cenario =>
        {
            cenario.Get.Url("/rest");
            cenario.WithRequestHeader(HeaderNames.Cookie, Juntar(CookiesDaSessao(host, login)));
            cenario.StatusCodeShouldBe(200);
        });

        login.Context.Response.Headers.Location.ToString().ShouldBe("/rest");
        pagina.Context.User.Identity?.Name.ShouldBe("admin.teste");
        pagina.Context.User.IsInRole("hub.admin").ShouldBeTrue();
        keycloak.ChamadasAoToken().ShouldHaveSingleItem()["grant_type"].ShouldBe("authorization_code");
    }

    [Fact]
    public async Task DeveVoltarSoParaUmCaminhoDoWeb_QuandoEntrarPeloLink()
    {
        var desafio = await bff.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/authentication/login?returnUrl=%2Frest");
            cenario.StatusCodeShouldBe(302);
        });
        var caminhoDoWeb = await DestinoDepoisDoLoginAsync("/rest?aba=dependencias");
        var outroSite = await DestinoDepoisDoLoginAsync("https://site.exemplo.com/rest");
        var semEsquema = await DestinoDepoisDoLoginAsync("//site.exemplo.com/rest");
        var barraInvertida = await DestinoDepoisDoLoginAsync("/\\site.exemplo.com/rest");
        var comTabulacao = await DestinoDepoisDoLoginAsync("/\t/site.exemplo.com/rest");
        var semRetorno = await DestinoDepoisDoLoginAsync(null);

        new Uri(desafio.Context.Response.Headers.Location.ToString()).GetLeftPart(UriPartial.Path)
            .ShouldBe(infraestrutura.Keycloak.EnderecoDeAutorizacao);
        caminhoDoWeb.ShouldBe("/rest?aba=dependencias");
        outroSite.ShouldBe("/rest");
        semEsquema.ShouldBe("/rest");
        barraInvertida.ShouldBe("/rest");
        comTabulacao.ShouldBe("/rest");
        semRetorno.ShouldBe("/rest");
    }

    [Fact]
    public async Task DeveVoltarParaARest_QuandoODestinoNaoForLocal()
    {
        using var keycloak = new KeycloakFalso();
        await using var host = await IniciarAsync(keycloak);

        // Sem sessão, o caminho pedido vira o destino depois do login: "//site" o navegador lê como outro site. O link de
        // login com um endereço de fora também volta para a /rest.
        var semEsquema = await EntrarAsync(host, keycloak, "admin.teste", SessaoTeste.PapeisAdmin, "//site-externo/x");
        var barraInvertida = await EntrarAsync(host, keycloak, "admin.teste", SessaoTeste.PapeisAdmin, "/\\site-externo/x");
        var comEsquema = await EntrarAsync(host, keycloak, "admin.teste", SessaoTeste.PapeisAdmin,
            "/authentication/login?returnUrl=" + Uri.EscapeDataString("https://site-externo/x"));
        var local = await EntrarAsync(host, keycloak, "admin.teste", SessaoTeste.PapeisAdmin, "/rest?aba=dependencias");

        semEsquema.Context.Response.Headers.Location.ToString().ShouldBe("/rest");
        // A barra invertida do caminho é guardada escapada (%5C): continua um caminho do próprio BFF.
        barraInvertida.Context.Response.Headers.Location.ToString().ShouldBe("/%5Csite-externo/x");
        comEsquema.Context.Response.Headers.Location.ToString().ShouldBe("/rest");
        local.Context.Response.Headers.Location.ToString().ShouldBe("/rest?aba=dependencias");
        foreach (var login in new[] { semEsquema, barraInvertida, comEsquema })
            CookiesDaSessao(host, login).ShouldNotBeEmpty();
    }

    [Fact]
    public void DeveEsperarOKeycloakNoMaximo10Segundos_QuandoConfigurarOOidc()
    {
        // Renovação travada não pode segurar a consulta da /rest além do limite da própria Api (10 s).
        OpcoesDoOidc(bff.Host).BackchannelTimeout.ShouldBe(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task DeveExigirHttpsNosMetadados_QuandoNaoForDevelopment()
    {
        // A configuração em http já não sobe fora do Development; aqui o http vai direto às opções do OIDC, para provar a
        // exigência do próprio handler.
        await using var producaoComHttp = await IniciarEmProducaoAsync(builder => builder.ConfigureTestServices(servicos =>
            servicos.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, opcoes => opcoes.Authority = infraestrutura.Keycloak.Authority)));
        await using var producaoComHttps = await IniciarEmProducaoAsync();
        await using var desenvolvimento = await BffTeste.IniciarAsync(infraestrutura, builder => builder.UseEnvironment("Development"));

        var falhaNaProducao = Should.Throw<InvalidOperationException>(() => OpcoesDoOidc(producaoComHttp));

        falhaNaProducao.Message.ShouldContain("HTTPS");
        OpcoesDoOidc(producaoComHttps).RequireHttpsMetadata.ShouldBeTrue();
        OpcoesDoOidc(desenvolvimento).RequireHttpsMetadata.ShouldBeFalse();
    }

    [Fact]
    public async Task DeveUsarOsCabecalhosDoProxySoDaRedeConfiavel_QuandoEstiverAtrasDoIngress()
    {
        await using var comRede = await BffTeste.IniciarAsync(infraestrutura, builder => builder.UseSetting("Seguranca:ProxyConfiavel:Redes:0", "10.0.0.0/8"));

        var pelaRedeConfiavel = await DesafioPeloProxyAsync(comRede, ipDoProxy: "10.1.2.3");
        var deForaDaRede = await DesafioPeloProxyAsync(comRede, ipDoProxy: "192.0.2.10");
        var semRedeConfigurada = await DesafioPeloProxyAsync(bff.Host, ipDoProxy: "10.1.2.3");

        // O TLS termina no ingress: só pela rede dele o BFF monta o redirect_uri em https e vê o IP do navegador.
        pelaRedeConfiavel.ShouldBe(("https://localhost/signin-oidc", "203.0.113.7"));
        deForaDaRede.ShouldBe(("http://localhost/signin-oidc", "192.0.2.10"));
        semRedeConfigurada.ShouldBe(("http://localhost/signin-oidc", "10.1.2.3"));
    }

    private static async Task<(string? RedirectUri, string? IpDoCliente)> DesafioPeloProxyAsync(IAlbaHost host, string ipDoProxy)
    {
        var desafio = await host.Scenario(cenario =>
        {
            cenario.Get.Url("/rest");
            cenario.ConfigureHttpContext(contexto => contexto.Connection.RemoteIpAddress = IPAddress.Parse(ipDoProxy));
            cenario.WithRequestHeader("X-Forwarded-Proto", "https");
            cenario.WithRequestHeader("X-Forwarded-For", "203.0.113.7");
            cenario.StatusCodeShouldBe(302);
        });
        var autorizacao = QueryHelpers.ParseQuery(new Uri(desafio.Context.Response.Headers.Location.ToString()).Query);

        return (autorizacao["redirect_uri"].ToString(), desafio.Context.Connection.RemoteIpAddress?.ToString());
    }

    private Task<IAlbaHost> IniciarEmProducaoAsync(Action<IWebHostBuilder>? configurar = null) =>
        BffTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Autenticacao:Authority", "https://keycloak.exemplo.com/realms/integrationhub");
            builder.UseSetting("Api:UrlBase", "https://api.exemplo.com");
            configurar?.Invoke(builder);
        });

    // Para onde o BFF manda o navegador depois do login: o endereço guardado no state do desafio.
    private async Task<string?> DestinoDepoisDoLoginAsync(string? returnUrl)
    {
        var desafio = await bff.Host.Scenario(cenario =>
        {
            cenario.Get.Url(returnUrl is null ? "/authentication/login" : "/authentication/login?returnUrl=" + Uri.EscapeDataString(returnUrl));
            cenario.StatusCodeShouldBe(302);
        });
        var state = QueryHelpers.ParseQuery(new Uri(desafio.Context.Response.Headers.Location.ToString()).Query)["state"].ToString();

        return OpcoesDoOidc(bff.Host).StateDataFormat.Unprotect(state)?.RedirectUri;
    }

    private Task<IAlbaHost> IniciarAsync(KeycloakFalso keycloak) =>
        BffTeste.IniciarAsync(infraestrutura, builder => builder.UseSetting("Autenticacao:Authority", keycloak.Authority));

    // Faz o caminho do navegador: abre a página, vai ao Keycloak e volta ao /signin-oidc com o code e os cookies do desafio.
    private static async Task<IScenarioResult> EntrarAsync(IAlbaHost host, KeycloakFalso keycloak, string usuario, string[] papeis,
        string pagina = "/rest")
    {
        var desafio = await host.Scenario(cenario =>
        {
            cenario.Get.Url(pagina);
            cenario.StatusCodeShouldBe(302);
        });
        var autorizacao = QueryHelpers.ParseQuery(new Uri(desafio.Context.Response.Headers.Location.ToString()).Query);
        keycloak.ResponderAoToken("access-token-do-login", "refresh-token-do-login",
            keycloak.CriarIdToken(usuario, papeis, autorizacao["nonce"].ToString()), 300);

        return await host.Scenario(cenario =>
        {
            cenario.Post
                .FormData(new Dictionary<string, string> { ["code"] = "codigo-de-teste", ["state"] = autorizacao["state"].ToString() })
                .ToUrl("/signin-oidc");
            cenario.WithRequestHeader(HeaderNames.Cookie, Juntar(SetCookieHeaderValue.ParseList(desafio.Context.Response.Headers.SetCookie)));
            cenario.StatusCodeShouldBe(302);
        });
    }

    private static List<SetCookieHeaderValue> CookiesDaSessao(IAlbaHost host, IScenarioResult resultado)
    {
        var nome = host.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme).Cookie.Name ?? string.Empty;

        return SetCookieHeaderValue.ParseList(resultado.Context.Response.Headers.SetCookie)
            .Where(cookie => cookie.Name.Value?.StartsWith(nome, StringComparison.Ordinal) == true)
            .ToList();
    }

    private static string Juntar(IEnumerable<SetCookieHeaderValue> cookies) =>
        string.Join("; ", cookies.Select(cookie => $"{cookie.Name}={cookie.Value}"));

    private static OpenIdConnectOptions OpcoesDoOidc(IAlbaHost host) =>
        host.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(OpenIdConnectDefaults.AuthenticationScheme);
}
