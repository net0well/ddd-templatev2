using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Web.Tests.Authentication;

public sealed class InicioTests(WebTeste web) : IClassFixture<WebTeste>
{
    [Fact]
    public async Task DeveRedirecionarParaARest_QuandoAbrirARaiz()
    {
        var sessao = SessaoTeste.Cookie(web.Host, "admin.teste", SessaoTeste.SoHubAdmin);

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
