using IntegrationHub.Web.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;

namespace IntegrationHub.Web.Tests.Authentication;

// O contexto traz o endpoint que a rota acharia para o caminho, com a policy dele.
public sealed class CookieRedirectEventsTests
{
    private const string Login = "http://localhost/authentication/login?ReturnUrl=%2Fapi";
    private const string AcessoNegado = "http://localhost/acesso-negado?ReturnUrl=%2Fapi";

    [Theory]
    [InlineData("/api/v1/status")]
    [InlineData("/API/v1/contas")]
    [InlineData("/swagger/v1/swagger.json")]
    public async Task DeveResponder401SemRedirecionar_QuandoAChamadaDaApiNaoTiverSessao(string caminho)
    {
        var contexto = Contexto(caminho, Login, Politicas.HubAdminApi);

        await CookieRedirectEvents.SemSessao(contexto);

        contexto.Response.StatusCode.ShouldBe(401);
        contexto.Response.Headers.Location.ToString().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/api/v1/status")]
    [InlineData("/swagger/v2/swagger.json")]
    public async Task DeveResponder403SemRedirecionar_QuandoAChamadaDaApiNaoTiverHubAdmin(string caminho)
    {
        var contexto = Contexto(caminho, AcessoNegado, Politicas.HubAdminApi);

        await CookieRedirectEvents.SemPermissao(contexto);

        contexto.Response.StatusCode.ShouldBe(403);
        contexto.Response.Headers.Location.ToString().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/rest")]
    [InlineData("/swagger")]
    [InlineData("/swagger/index.html")]
    [InlineData("/apis")]
    public async Task DeveRedirecionar_QuandoForUmaPagina(string caminho)
    {
        var semSessao = Contexto(caminho, Login, Politicas.HubAdmin);
        var semPermissao = Contexto(caminho, AcessoNegado, Politicas.HubAdmin);

        await CookieRedirectEvents.SemSessao(semSessao);
        await CookieRedirectEvents.SemPermissao(semPermissao);

        semSessao.Response.StatusCode.ShouldBe(302);
        semSessao.Response.Headers.Location.ToString().ShouldBe(Login);
        semPermissao.Response.StatusCode.ShouldBe(302);
        semPermissao.Response.Headers.Location.ToString().ShouldBe(AcessoNegado);
    }

    private static RedirectContext<CookieAuthenticationOptions> Contexto(string caminho, string destino, string politica)
    {
        var http = new DefaultHttpContext();
        http.Request.Path = caminho;
        http.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new AuthorizeAttribute(politica)), caminho));
        var esquema = new AuthenticationScheme(CookieAuthenticationDefaults.AuthenticationScheme, null, typeof(CookieAuthenticationHandler));

        return new RedirectContext<CookieAuthenticationOptions>(http, esquema, new CookieAuthenticationOptions(), new AuthenticationProperties(), destino);
    }
}
