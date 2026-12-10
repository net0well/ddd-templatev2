using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Web.Tests.Authentication;

public sealed class LogoutTests(Infraestrutura infraestrutura, WebTeste web) : IClassFixture<WebTeste>
{
    [Fact]
    public async Task DeveEncerrarASessao_QuandoOLogoutVierComXCsrf()
    {
        var sessao = SessaoTeste.Cookie(web.Host, "admin.teste", SessaoTeste.SoHubAdmin);

        // Como o app chama: POST sem corpo, com o cookie da sessão e o X-CSRF. O fetch do app não segue redirecionamento
        // para o Keycloak, então a URL do logout dele vem no corpo, e o app leva o navegador até ela.
        var saida = await web.Host.Scenario(cenario =>
        {
            cenario.Post.Url("/authentication/logout");
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.WithRequestHeader("X-CSRF", "1");
            cenario.StatusCodeShouldBe(200);
        });
        using var json = JsonDocument.Parse(await saida.ReadAsTextAsync());
        var keycloak = new Uri(json.RootElement.GetProperty("url").GetString().ShouldNotBeNull());
        var parametros = QueryHelpers.ParseQuery(keycloak.Query);
        var volta = await web.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/signout-callback-oidc?state=" + Uri.EscapeDataString(parametros["state"].ToString()));
            cenario.StatusCodeShouldBe(302);
        });

        saida.Context.Response.ContentType.ShouldNotBeNull().ShouldStartWith("application/json");
        saida.Context.Response.Headers.Location.ToString().ShouldBeEmpty();
        json.RootElement.EnumerateObject().Select(campo => campo.Name).ShouldBe(["url"]);
        keycloak.GetLeftPart(UriPartial.Path).ShouldBe(infraestrutura.Keycloak.EnderecoDeLogout);
        parametros["id_token_hint"].ToString().ShouldBe(SessaoTeste.IdToken);
        parametros["post_logout_redirect_uri"].ToString().ShouldEndWith("/signout-callback-oidc");
        var cookieApagado = CookiesDaSessao(saida, sessao).ShouldHaveSingleItem();
        cookieApagado.Value.ToString().ShouldBeEmpty();
        cookieApagado.Expires.ShouldNotBeNull().ShouldBeLessThan(TimeProvider.System.GetUtcNow());
        volta.Context.Response.Headers.Location.ToString().ShouldBe("/rest");
    }

    [Fact]
    public async Task DeveResponder403SemSair_QuandoOLogoutVierSemXCsrf()
    {
        var sessao = SessaoTeste.Cookie(web.Host, "admin.teste", SessaoTeste.SoHubAdmin);

        // Um formulário de outro site manda o cookie, mas não consegue mandar o cabeçalho.
        var semCabecalho = await web.Host.Scenario(cenario =>
        {
            cenario.Post.FormData([]).ToUrl("/authentication/logout");
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.StatusCodeShouldBe(403);
        });
        var comOutroValor = await web.Host.Scenario(cenario =>
        {
            cenario.Post.Url("/authentication/logout");
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.WithRequestHeader("X-CSRF", "0");
            cenario.StatusCodeShouldBe(403);
        });
        // A sessão continua valendo depois da recusa.
        var depois = await web.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/bff/sessao");
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.StatusCodeShouldBe(200);
        });

        foreach (var recusa in new[] { semCabecalho, comOutroValor })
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
