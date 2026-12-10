using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Web.Tests.Authentication;

public sealed class LogoutTests(Infraestrutura infraestrutura, WebTeste web) : IClassFixture<WebTeste>
{
    private const string CampoDoToken = "__RequestVerificationToken";

    [Fact]
    public async Task DeveEncerrarASessao_QuandoOLogoutVierComTokenAntiforgery()
    {
        var sessao = SessaoTeste.Cookie(web.Host, "admin.teste", SessaoTeste.SoHubAdmin);
        var antiforgery = await SessaoTeste.AntiforgeryAsync(web.Host, sessao);

        // Como o navegador envia o formulário do app: o cookie da sessão, o cookie antiforgery e o token no campo padrão.
        // O id token vai só no redirecionamento para o Keycloak, sem passar pelo JavaScript do app.
        var saida = await web.Host.Scenario(cenario =>
        {
            cenario.Post.FormData(new Dictionary<string, string> { [CampoDoToken] = antiforgery.Token }).ToUrl("/authentication/logout");
            cenario.WithRequestHeader(HeaderNames.Cookie, $"{sessao}; {antiforgery.Cookie}");
            cenario.StatusCodeShouldBe(302);
        });
        var keycloak = new Uri(saida.Context.Response.Headers.Location.ToString());
        var parametros = QueryHelpers.ParseQuery(keycloak.Query);
        var volta = await web.Host.Scenario(cenario =>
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
        var sessao = SessaoTeste.Cookie(web.Host, "admin.teste", SessaoTeste.SoHubAdmin);
        var antiforgery = await SessaoTeste.AntiforgeryAsync(web.Host, sessao);
        // O token de outro usuário não vale para esta sessão.
        var deOutroUsuario = await SessaoTeste.AntiforgeryAsync(web.Host, SessaoTeste.Cookie(web.Host, "consulta.teste", SessaoTeste.SemHubAdmin));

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
            recusas.Add(await web.Host.Scenario(cenario =>
            {
                cenario.Post.FormData(campos).ToUrl("/authentication/logout");
                cenario.WithRequestHeader(HeaderNames.Cookie, cookies);
                cenario.StatusCodeShouldBe(400);
            }));
        }
        // O cabeçalho X-CSRF não substitui o token.
        recusas.Add(await web.Host.Scenario(cenario =>
        {
            cenario.Post.Url("/authentication/logout");
            cenario.WithRequestHeader(HeaderNames.Cookie, $"{sessao}; {antiforgery.Cookie}");
            cenario.WithRequestHeader("X-CSRF", "1");
            cenario.StatusCodeShouldBe(400);
        }));
        // A sessão continua valendo depois da recusa.
        var depois = await web.Host.Scenario(cenario =>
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
    public async Task DeveDeclararARegraDeAcesso_QuandoNaoHouverSessao()
    {
        var saida = await web.Host.Scenario(cenario =>
        {
            cenario.Post.FormData([]).ToUrl("/authentication/logout");
            cenario.StatusCodeShouldBe(302);
        });
        var naoEncontrada = await web.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/nao-encontrada");
            cenario.StatusCodeShouldBe(302);
        });
        var endpoints = web.Host.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();
        var doLogout = endpoints.Where(endpoint => endpoint.RoutePattern.RawText?.Trim('/') == "authentication/logout").ToList();
        // A /nao-encontrada é rota do app: quem a atende é o endpoint de fallback que entrega o app.
        var daNaoEncontrada = endpoints.Where(endpoint => endpoint.Order == int.MaxValue).ToList();

        // Sem sessão o logout não roda: o desafio leva ao login do Keycloak, e não ao logout dele.
        new Uri(saida.Context.Response.Headers.Location.ToString()).GetLeftPart(UriPartial.Path).ShouldBe(infraestrutura.Keycloak.EnderecoDeAutorizacao);
        new Uri(naoEncontrada.Context.Response.Headers.Location.ToString()).GetLeftPart(UriPartial.Path).ShouldBe(infraestrutura.Keycloak.EnderecoDeAutorizacao);
        // A regra é de cada endpoint, não só da FallbackPolicy.
        doLogout.ShouldNotBeEmpty();
        daNaoEncontrada.ShouldNotBeEmpty();
        foreach (var endpoint in doLogout.Concat(daNaoEncontrada))
        {
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().ShouldNotBeEmpty(endpoint.DisplayName);
            endpoint.Metadata.GetMetadata<IAllowAnonymous>().ShouldBeNull(endpoint.DisplayName);
        }
    }

    private static List<SetCookieHeaderValue> CookiesDaSessao(Alba.IScenarioResult resultado, string sessao) =>
        SetCookieHeaderValue.ParseList(resultado.Context.Response.Headers.SetCookie)
            .Where(cookie => cookie.Name.ToString() == sessao.Split('=')[0])
            .ToList();
}
