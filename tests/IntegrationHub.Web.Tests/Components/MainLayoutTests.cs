using Bunit;
using IntegrationHub.Web.Components.Layout;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor.Services;

namespace IntegrationHub.Web.Tests.Components;

public sealed class MainLayoutTests : BunitContext
{
    public MainLayoutTests()
    {
        Tela.Preparar(this, "Staging", ("Painel do Aspire", "https://localhost:17044"));
        AddAuthorization().SetAuthorized("admin.teste");
    }

    [Fact]
    public async Task DeveMostrarOUsuarioEOSair_QuandoRenderizarOLayout()
    {
        var layout = Renderizar(larguraDaJanela: 1440);

        var usuario = layout.Find(".barra .usuario-nome").TextContent;
        var sairComOMenuFechado = layout.FindAll("form.sair").Count;
        // O clique no menu do usuário é tratado pelo script do MudBlazor; o teclado (Enter) abre pelo componente.
        await layout.Find(".barra .mud-menu-activator").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });

        usuario.ShouldBe("admin.teste");
        sairComOMenuFechado.ShouldBe(0);
        var sair = layout.Find("form.sair");
        sair.GetAttribute("method").ShouldBe("post");
        sair.GetAttribute("action").ShouldBe("authentication/logout");
        var antiforgery = sair.QuerySelector($"input[type='hidden'][name='{AntiforgeryDeTeste.Campo}']").ShouldNotBeNull();
        antiforgery.GetAttribute("value").ShouldBe(AntiforgeryDeTeste.Token);
        var botao = sair.QuerySelector("button[type='submit']").ShouldNotBeNull();
        botao.TextContent.Trim().ShouldBe("Sair");
    }

    [Fact]
    public async Task DeveAbrirEFecharOMenu_QuandoUsarOBotaoDeMenu()
    {
        var layout = Renderizar(larguraDaJanela: 1440);
        layout.WaitForAssertion(() => MenuAberto(layout).ShouldBeTrue());

        var noInicio = MenuAberto(layout);
        await layout.Find("button[aria-label='Menu']").ClickAsync(new MouseEventArgs());
        var depoisDoPrimeiroClique = MenuAberto(layout);
        await layout.Find("button[aria-label='Menu']").ClickAsync(new MouseEventArgs());
        var depoisDoSegundoClique = MenuAberto(layout);

        noInicio.ShouldBeTrue();
        depoisDoPrimeiroClique.ShouldBeFalse();
        depoisDoSegundoClique.ShouldBeTrue();
    }

    [Fact]
    public async Task DeveComecarComOMenuFechado_QuandoALarguraForDeCelular()
    {
        var layout = Renderizar(larguraDaJanela: 390);
        layout.WaitForAssertion(() => MenuAberto(layout).ShouldBeFalse());

        var noInicio = MenuAberto(layout);
        await layout.Find("button[aria-label='Menu']").ClickAsync(new MouseEventArgs());
        var depoisDoClique = MenuAberto(layout);

        noInicio.ShouldBeFalse();
        depoisDoClique.ShouldBeTrue();
    }

    [Fact]
    public void DeveMostrarOSeloDoAmbienteDoWeb_QuandoRenderizarOLayout()
    {
        var layout = Renderizar(larguraDaJanela: 1440);

        var selo = layout.Find(".barra .ambiente");

        selo.TextContent.ShouldBe("Homologação");
        selo.ClassList.ShouldContain("ambiente-hml");
        layout.Find(".barra .marca").TextContent.ShouldBe("IntegrationHub");
        layout.Find(".barra .marca-sub").TextContent.ShouldBe("Administração");
    }

    // A largura da janela decide se o menu responsivo começa aberto (desktop) ou fechado (celular).
    private IRenderedComponent<MainLayout> Renderizar(int larguraDaJanela)
    {
        JSInterop.Setup<BrowserWindowSize>("mudResizeListener.getBrowserWindowSize")
            .SetResult(new BrowserWindowSize { Width = larguraDaJanela, Height = 900 });

        return Render<MainLayout>(parametros => parametros.Add(layout => layout.Body,
            (RenderFragment)(conteudo => conteudo.AddMarkupContent(0, "<p>Página</p>"))));
    }

    private static bool MenuAberto(IRenderedComponent<MainLayout> layout)
    {
        var menu = layout.Find(".mud-drawer");
        menu.ClassList.Contains("mud-drawer--open").ShouldNotBe(menu.ClassList.Contains("mud-drawer--closed"));

        return menu.ClassList.Contains("mud-drawer--open");
    }
}
