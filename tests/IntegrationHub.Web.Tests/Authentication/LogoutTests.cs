using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Web.Tests.Authentication;

public sealed class LogoutTests(Infraestrutura infraestrutura, WebDeTeste web) : IClassFixture<WebDeTeste>
{
    [Fact]
    public async Task DeveEncerrarOCookieEOKeycloak_QuandoUsarSair()
    {
        var sessao = SessaoDeTeste.Cookie(web.Host, "admin.teste", SessaoDeTeste.SoHubAdmin);
        var antiforgery = await AntiforgeryDaSessaoAsync(sessao);

        var saida = await web.Host.Scenario(cenario =>
        {
            cenario.Post.FormData(new Dictionary<string, string> { [antiforgery.Campo] = antiforgery.Token }).ToUrl("/authentication/logout");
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
        parametros["id_token_hint"].ToString().ShouldBe(SessaoDeTeste.IdToken);
        parametros["post_logout_redirect_uri"].ToString().ShouldEndWith("/signout-callback-oidc");
        var cookieApagado = CookiesDaSessao(saida, sessao).ShouldHaveSingleItem();
        cookieApagado.Value.ToString().ShouldBeEmpty();
        cookieApagado.Expires.ShouldNotBeNull().ShouldBeLessThan(TimeProvider.System.GetUtcNow());
        volta.Context.Response.Headers.Location.ToString().ShouldBe("/rest");
    }

    [Fact]
    public async Task DeveRecusarOSair_QuandoFaltarOTokenDeAntiforgery()
    {
        var sessao = SessaoDeTeste.Cookie(web.Host, "admin.teste", SessaoDeTeste.SoHubAdmin);

        var saida = await web.Host.Scenario(cenario =>
        {
            cenario.Post.FormData([]).ToUrl("/authentication/logout");
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.StatusCodeShouldBe(400);
        });

        saida.Context.Response.Headers.Location.ToString().ShouldBeEmpty();
        CookiesDaSessao(saida, sessao).ShouldBeEmpty();
    }

    // Par cookie e token que uma página do Web emitiria para o mesmo usuário da sessão.
    private async Task<(string Cookie, string Campo, string Token)> AntiforgeryDaSessaoAsync(string sessao)
    {
        await using var escopo = web.Host.Services.CreateAsyncScope();
        var contexto = new DefaultHttpContext { RequestServices = escopo.ServiceProvider };
        contexto.Request.Headers.Cookie = sessao;
        contexto.User = (await contexto.AuthenticateAsync()).Principal ?? throw new InvalidOperationException("A sessão de teste não autenticou.");
        var tokens = escopo.ServiceProvider.GetRequiredService<IAntiforgery>().GetTokens(contexto);
        var nomeDoCookie = escopo.ServiceProvider.GetRequiredService<IOptions<AntiforgeryOptions>>().Value.Cookie.Name;

        return ($"{nomeDoCookie}={tokens.CookieToken}", tokens.FormFieldName, tokens.RequestToken ?? string.Empty);
    }

    private static List<SetCookieHeaderValue> CookiesDaSessao(Alba.IScenarioResult resultado, string sessao) =>
        SetCookieHeaderValue.ParseList(resultado.Context.Response.Headers.SetCookie)
            .Where(cookie => cookie.Name.ToString() == sessao.Split('=')[0])
            .ToList();
}
