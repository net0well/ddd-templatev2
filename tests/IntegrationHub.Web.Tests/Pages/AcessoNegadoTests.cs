using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Web.Tests.Pages;

public sealed class AcessoNegadoTests(Infraestrutura infraestrutura, WebDeTeste web) : IClassFixture<WebDeTeste>
{
    [Fact]
    public async Task DeveResponder403ComAPaginaAcessoNegado_QuandoOUsuarioNaoTiverHubAdmin()
    {
        var sessao = SessaoDeTeste.Cookie(web.Host, "consulta.teste", SessaoDeTeste.SemHubAdmin);

        var rest = await web.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/rest");
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.StatusCodeShouldBe(302);
        });
        var destino = new Uri(rest.Context.Response.Headers.Location.ToString());
        var acessoNegado = await web.Host.Scenario(cenario =>
        {
            cenario.Get.Url(destino.PathAndQuery);
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.StatusCodeShouldBe(403);
        });

        destino.AbsolutePath.ShouldBe("/acesso-negado");
        (await acessoNegado.ReadAsTextAsync()).ShouldContain("<h1>Acesso negado</h1>");
    }

    [Fact]
    public async Task DeveIrAoLogin_QuandoAbrirOAcessoNegadoSemSessao()
    {
        var resultado = await web.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/acesso-negado");
            cenario.StatusCodeShouldBe(302);
        });

        new Uri(resultado.Context.Response.Headers.Location.ToString()).GetLeftPart(UriPartial.Path)
            .ShouldBe(infraestrutura.Keycloak.EnderecoDeAutorizacao);
    }
}
