namespace IntegrationHub.Web.Tests.Pages;

public sealed class AcessoNegadoTests(Infraestrutura infraestrutura, WebTeste web) : IClassFixture<WebTeste>
{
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
