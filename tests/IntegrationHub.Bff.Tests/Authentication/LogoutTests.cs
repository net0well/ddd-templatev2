using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Bff.Tests.Authentication;

public sealed class LogoutTests(Infraestrutura infraestrutura, BffTeste bff) : IClassFixture<BffTeste>
{
    private const string CampoDoToken = "__RequestVerificationToken";

    [Fact]
    public async Task DeveEncerrarASessao_QuandoOLogoutVierComTokenAntiforgery()
    {
        var sessao = SessaoTeste.Cookie(bff.Host, "admin.teste", SessaoTeste.PapeisAdmin);
        var antiforgery = await SessaoTeste.AntiforgeryAsync(bff.Host, sessao);

        // Como o navegador envia o formulário do app: o cookie da sessão, o cookie antiforgery e o token no campo padrão.
        // O id token vai só no redirecionamento para o Keycloak, sem passar pelo JavaScript do app.
        var saida = await bff.Host.Scenario(cenario =>
        {
            cenario.Post.FormData(new Dictionary<string, string> { [CampoDoToken] = antiforgery.Token }).ToUrl("/authentication/logout");
            cenario.WithRequestHeader(HeaderNames.Cookie, $"{sessao}; {antiforgery.Cookie}");
            cenario.StatusCodeShouldBe(302);
        });
        var keycloak = new Uri(saida.Context.Response.Headers.Location.ToString());
        var parametros = QueryHelpers.ParseQuery(keycloak.Query);
        var volta = await bff.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/signout-callback-oidc?state=" + Uri.EscapeDataString(parametros["state"].ToString()));
            cenario.StatusCodeShouldBe(302);
        });

        keycloak.GetLeftPart(UriPartial.Path).ShouldBe(infraestrutura.Keycloak.EnderecoDeLogout);
        parametros["id_token_hint"].ToString().ShouldBe(SessaoTeste.IdToken);
        parametros["post_logout_redirect_uri"].ToString().ShouldEndWith("/signout-callback-oidc");
        (await saida.ReadAsTextAsync()).ShouldBeEmpty();
        var cookieApagado = CookiesDaSessao(saida, sessao).ShouldHaveSingleItem();
        cookieApagado.Value.ToString().ShouldBeEmpty();
        cookieApagado.Expires.ShouldNotBeNull().ShouldBeLessThan(TimeProvider.System.GetUtcNow());
        volta.Context.Response.Headers.Location.ToString().ShouldBe("/rest");
    }

    [Fact]
    public async Task DeveResponder400SemSair_QuandoOLogoutVierSemTokenAntiforgery()
    {
        var sessao = SessaoTeste.Cookie(bff.Host, "admin.teste", SessaoTeste.PapeisAdmin);
        var antiforgery = await SessaoTeste.AntiforgeryAsync(bff.Host, sessao);
        // O token de outro usuário não vale para esta sessão.
        var deOutroUsuario = await SessaoTeste.AntiforgeryAsync(bff.Host, SessaoTeste.Cookie(bff.Host, "consulta.teste", SessaoTeste.PapeisAnalista));

        // Um formulário de outro site manda o cookie da sessão, mas não conhece o token.
        var recusas = new List<Alba.IScenarioResult>();
        foreach (var (cookies, campos) in new (string, Dictionary<string, string>)[]
        {
            (sessao, []),
            ($"{sessao}; {antiforgery.Cookie}", []),
            ($"{sessao}; {antiforgery.Cookie}", new() { [CampoDoToken] = "token-inventado" }),
            ($"{sessao}; {deOutroUsuario.Cookie}", new() { [CampoDoToken] = deOutroUsuario.Token }),
            (sessao, new() { [CampoDoToken] = antiforgery.Token }),
        })
        {
            recusas.Add(await bff.Host.Scenario(cenario =>
            {
                cenario.Post.FormData(campos).ToUrl("/authentication/logout");
                cenario.WithRequestHeader(HeaderNames.Cookie, cookies);
                cenario.StatusCodeShouldBe(400);
            }));
        }
        // O cabeçalho X-CSRF não substitui o token.
        recusas.Add(await bff.Host.Scenario(cenario =>
        {
            cenario.Post.Url("/authentication/logout");
            cenario.WithRequestHeader(HeaderNames.Cookie, $"{sessao}; {antiforgery.Cookie}");
            cenario.WithRequestHeader("X-CSRF", "1");
            cenario.StatusCodeShouldBe(400);
        }));
        // A sessão continua valendo depois da recusa.
        var depois = await bff.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/bff/sessao");
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.StatusCodeShouldBe(200);
        });

        foreach (var recusa in recusas)
        {
            recusa.Context.Response.Headers.Location.ToString().ShouldBeEmpty();
            CookiesDaSessao(recusa, sessao).ShouldBeEmpty();
        }
        depois.Context.User.Identity?.Name.ShouldBe("admin.teste");
    }

    [Fact]
    public async Task DeveLevarAoLogoutDoKeycloakSemIdToken_QuandoNaoHouverSessao()
    {
        // Cookie do BFF vencido ou apagado com o login do Keycloak ainda ativo. O formulário do app ainda leva o token
        // antiforgery da sessão que acabou, que não vale sem ela.
        var saida = await bff.Host.Scenario(cenario =>
        {
            cenario.Post.FormData(new Dictionary<string, string> { [CampoDoToken] = "token-da-sessao-que-acabou" }).ToUrl("/authentication/logout");
            cenario.StatusCodeShouldBe(302);
        });
        var keycloak = new Uri(saida.Context.Response.Headers.Location.ToString());
        var parametros = QueryHelpers.ParseQuery(keycloak.Query);
        var volta = await bff.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/signout-callback-oidc?state=" + Uri.EscapeDataString(parametros["state"].ToString()));
            cenario.StatusCodeShouldBe(302);
        });

        // Vai ao logout do Keycloak, e não ao login: sem o id token, o client identifica o pedido e o Keycloak pede ao
        // usuário que confirme a saída, em vez de o login único trazê-lo de volta logado.
        keycloak.GetLeftPart(UriPartial.Path).ShouldBe(infraestrutura.Keycloak.EnderecoDeLogout);
        parametros["client_id"].ToString().ShouldBe("integrationhub-web");
        parametros["post_logout_redirect_uri"].ToString().ShouldEndWith("/signout-callback-oidc");
        parametros.ShouldNotContainKey("id_token_hint");
        (await saida.ReadAsTextAsync()).ShouldBeEmpty();
        volta.Context.Response.Headers.Location.ToString().ShouldBe("/rest");
    }

    [Fact]
    public async Task DeveDeclararARegraDeAcesso_QuandoNaoHouverSessao()
    {
        var naoEncontrada = await bff.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/nao-encontrada");
            cenario.StatusCodeShouldBe(302);
        });
        var endpoints = bff.Host.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();
        var doLogout = endpoints.Where(endpoint => endpoint.RoutePattern.RawText?.Trim('/') == "authentication/logout").ToList();
        // A /nao-encontrada é rota do app: quem a atende é o endpoint de fallback que entrega o app.
        var daNaoEncontrada = endpoints.Where(endpoint => endpoint.Order == int.MaxValue).ToList();

        new Uri(naoEncontrada.Context.Response.Headers.Location.ToString()).GetLeftPart(UriPartial.Path).ShouldBe(infraestrutura.Keycloak.EnderecoDeAutorizacao);
        // A regra é de cada endpoint, não só da FallbackPolicy: o logout é anônimo de propósito, para quem perdeu a sessão
        // do BFF também sair do Keycloak; a rota do app exige sessão.
        doLogout.ShouldNotBeEmpty();
        daNaoEncontrada.ShouldNotBeEmpty();
        foreach (var endpoint in doLogout)
            endpoint.Metadata.GetMetadata<IAllowAnonymous>().ShouldNotBeNull(endpoint.DisplayName);
        foreach (var endpoint in daNaoEncontrada)
        {
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().ShouldNotBeEmpty(endpoint.DisplayName);
            endpoint.Metadata.GetMetadata<IAllowAnonymous>().ShouldBeNull(endpoint.DisplayName);
        }
    }

    [Fact]
    public async Task DeveMarcarOCookieAntiforgeryComoSeguro_QuandoOPedidoVierEmHttps()
    {
        var opcoes = bff.Host.Services.GetRequiredService<IOptions<AntiforgeryOptions>>().Value.Cookie;
        var sessao = SessaoTeste.Cookie(bff.Host, "admin.teste", SessaoTeste.PapeisAdmin);

        // O cookie que acompanha o token do logout nasce no /bff/sessao.
        var cookies = new List<(bool Secure, bool HttpOnly, Microsoft.Net.Http.Headers.SameSiteMode SameSite)>();
        foreach (var esquema in new[] { "https", "http" })
        {
            var resposta = await bff.Host.Scenario(cenario =>
            {
                cenario.Get.Url("/bff/sessao");
                cenario.ConfigureHttpContext(contexto => contexto.Request.Scheme = esquema);
                cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
                cenario.StatusCodeShouldBe(200);
            });
            var cookie = SetCookieHeaderValue.ParseList(resposta.Context.Response.Headers.SetCookie)
                .Single(item => item.Name.ToString().StartsWith(".AspNetCore.Antiforgery.", StringComparison.Ordinal));
            cookies.Add((cookie.Secure, cookie.HttpOnly, cookie.SameSite));
        }

        opcoes.SecurePolicy.ShouldBe(CookieSecurePolicy.SameAsRequest);
        opcoes.HttpOnly.ShouldBeTrue();
        opcoes.SameSite.ShouldBe(Microsoft.AspNetCore.Http.SameSiteMode.Strict);
        // Em https o navegador só devolve o cookie por conexão cifrada; num http local ele vai sem a marca.
        cookies.ShouldBe(
        [
            (true, true, Microsoft.Net.Http.Headers.SameSiteMode.Strict),
            (false, true, Microsoft.Net.Http.Headers.SameSiteMode.Strict),
        ]);
    }

    private static List<SetCookieHeaderValue> CookiesDaSessao(Alba.IScenarioResult resultado, string sessao) =>
        SetCookieHeaderValue.ParseList(resultado.Context.Response.Headers.SetCookie)
            .Where(cookie => cookie.Name.ToString() == sessao.Split('=')[0])
            .ToList();
}
