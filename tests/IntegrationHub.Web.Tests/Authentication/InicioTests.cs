using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Web.Tests.Authentication;

public sealed class InicioTests(WebDeTeste web) : IClassFixture<WebDeTeste>
{
    [Fact]
    public async Task DeveRedirecionarParaARest_QuandoAbrirARaiz()
    {
        var sessao = SessaoDeTeste.Cookie(web.Host, "admin.teste", SessaoDeTeste.SoHubAdmin);

        var semSessao = await web.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/");
            cenario.StatusCodeShouldBe(302);
        });
        var comSessao = await web.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/");
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.StatusCodeShouldBe(302);
        });

        semSessao.Context.Response.Headers.Location.ToString().ShouldBe("/rest");
        comSessao.Context.Response.Headers.Location.ToString().ShouldBe("/rest");
    }
}
