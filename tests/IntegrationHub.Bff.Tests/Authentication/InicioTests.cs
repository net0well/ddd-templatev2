using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Bff.Tests.Authentication;

public sealed class InicioTests(BffTeste bff) : IClassFixture<BffTeste>
{
    [Fact]
    public async Task DeveRedirecionarParaARest_QuandoAbrirARaiz()
    {
        var sessao = SessaoTeste.Cookie(bff.Host, "admin.teste", SessaoTeste.PapeisAdmin);

        var semSessao = await bff.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/");
            cenario.StatusCodeShouldBe(302);
        });
        var comSessao = await bff.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/");
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.StatusCodeShouldBe(302);
        });

        semSessao.Context.Response.Headers.Location.ToString().ShouldBe("/rest");
        comSessao.Context.Response.Headers.Location.ToString().ShouldBe("/rest");
    }
}
