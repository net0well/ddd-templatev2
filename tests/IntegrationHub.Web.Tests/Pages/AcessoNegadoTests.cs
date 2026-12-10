using AngleSharp.Dom;
using AngleSharp.Html.Parser;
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
        var pagina = await new HtmlParser().ParseDocumentAsync(await acessoNegado.ReadAsTextAsync());
        pagina.QuerySelector("h1").ShouldNotBeNull().TextContent.ShouldBe("Acesso negado");
        var aviso = pagina.QuerySelector(".painel-aviso").ShouldNotBeNull();
        Texto(aviso.QuerySelector("p")!).ShouldBe(
            "O usuário consulta.teste não tem o papel hub.admin, necessário para acessar o IntegrationHub Web.");
        aviso.QuerySelector("p strong").ShouldNotBeNull().TextContent.ShouldBe("consulta.teste");
        aviso.QuerySelector("p code").ShouldNotBeNull().TextContent.ShouldBe("hub.admin");
        Texto(aviso.QuerySelector("p.secundario")!).ShouldBe("Peça o papel ao administrador do Keycloak ou entre com outro usuário.");
        // "Sair" é o POST de logout com o token de antiforgery da página.
        var sair = aviso.QuerySelector("form").ShouldNotBeNull();
        sair.GetAttribute("method").ShouldBe("post");
        sair.GetAttribute("action").ShouldBe("authentication/logout");
        sair.QuerySelector("input[type='hidden'][name='__RequestVerificationToken']").ShouldNotBeNull()
            .GetAttribute("value").ShouldNotBeNullOrWhiteSpace();
        Texto(sair.QuerySelector("button[type='submit']")!).ShouldBe("Sair e entrar com outro usuário");
        // Nenhum dado da Api.
        pagina.QuerySelector(".resumo").ShouldBeNull();
        pagina.QuerySelector("table").ShouldBeNull();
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

    private static string Texto(IElement elemento) =>
        string.Join(' ', elemento.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
