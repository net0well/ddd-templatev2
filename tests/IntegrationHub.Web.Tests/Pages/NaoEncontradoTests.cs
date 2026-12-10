using Bunit;
using IntegrationHub.Web.Components.Pages;
using IntegrationHub.Web.Tests.Components;

namespace IntegrationHub.Web.Tests.Pages;

public sealed class NaoEncontradoTests : BunitContext
{
    [Fact]
    public void DeveAvisarQueAPaginaNaoExiste_QuandoORouterNaoAcharOEndereco()
    {
        Tela.Preparar(this, "Development");

        var pagina = Render<NaoEncontrado>();

        pagina.Find("h1").TextContent.ShouldBe("Página não encontrada");
        pagina.Find(".painel-aviso p").TextContent.Trim().ShouldBe("O endereço aberto não existe no IntegrationHub Web.");
        var voltar = pagina.Find(".painel-aviso a");
        voltar.GetAttribute("href").ShouldBe("/rest");
        voltar.TextContent.Trim().ShouldBe("Voltar para o status");
    }
}
