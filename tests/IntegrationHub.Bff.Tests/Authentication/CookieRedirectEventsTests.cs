using IntegrationHub.Bff.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Bff.Tests.Authentication;

// O contexto traz o endpoint que a rota acharia para o caminho, com a policy dele.
public sealed class CookieRedirectEventsTests
{
    private const string Login = "http://localhost/authentication/login?ReturnUrl=%2Fapi";
    private const string AcessoNegado = "http://localhost/acesso-negado?ReturnUrl=%2Fapi";

    // A policy de página com o papel que ela exige, como no BFF.
    private static readonly IServiceProvider Servicos = new ServiceCollection()
        .AddAuthorizationBuilder()
        .AddPolicy(Politicas.HubAdmin, politica => politica.RequireRole(Politicas.PapelHubAdmin))
        .Services
        .BuildServiceProvider();

    [Theory]
    [InlineData("/api/v1/status", Politicas.HubAnalistaApi)]
    [InlineData("/API/v1/contas", Politicas.HubAnalistaApi)]
    [InlineData("/swagger/v1/swagger.json", Politicas.HubAdminApi)]
    public async Task DeveResponder401SemRedirecionar_QuandoAChamadaDaApiNaoTiverSessao(string caminho, string politica)
    {
        var contexto = Contexto(caminho, Login, politica);

        await CookieRedirectEvents.SemSessao(contexto);

        contexto.Response.StatusCode.ShouldBe(401);
        contexto.Response.Headers.Location.ToString().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/api/v1/status", Politicas.HubAnalistaApi)]
    [InlineData("/swagger/v2/swagger.json", Politicas.HubAdminApi)]
    public async Task DeveResponder403SemRedirecionar_QuandoAChamadaDaApiNaoTiverOPapel(string caminho, string politica)
    {
        var contexto = Contexto(caminho, AcessoNegado, politica);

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
        semPermissao.Response.Headers.Location.ToString().ShouldBe(AcessoNegado + "&papel=hub.admin");
    }

    private static RedirectContext<CookieAuthenticationOptions> Contexto(string caminho, string destino, string politica)
    {
        var http = new DefaultHttpContext { RequestServices = Servicos };
        http.Request.Path = caminho;
        http.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new AuthorizeAttribute(politica)), caminho));
        var esquema = new AuthenticationScheme(CookieAuthenticationDefaults.AuthenticationScheme, null, typeof(CookieAuthenticationHandler));

        return new RedirectContext<CookieAuthenticationOptions>(http, esquema, new CookieAuthenticationOptions(), new AuthenticationProperties(), destino);
    }
}
