using AngleSharp.Dom;
using Bunit;
using IntegrationHub.Web.Components.Layout;

namespace IntegrationHub.Web.Tests.Components;

public sealed class MenuLateralTests : BunitContext
{
    private static readonly (string Nome, string Url)[] LinksDoDesenvolvimento =
        [("Painel do Aspire", "https://localhost:17044"), ("Grafana", "https://grafana.exemplo.com/d/hub")];

    [Fact]
    public void DeveTerAsSecoesEOsItens_QuandoRenderizarOMenu()
    {
        Tela.Preparar(this, "Development", LinksDoDesenvolvimento);

        var menu = Render<MenuLateral>();

        Secoes(menu).ShouldBe(
        [
            "Monitoramento: Status",
            "Integrações: Sincronizações em breve, Lotes em breve, Exportações em breve",
            "Operação: Hangfire em breve",
            "Administração: Usuários em breve",
            "Ferramentas: Swagger, Painel do Aspire, Grafana",
        ]);
        Link(menu, "Status").GetAttribute("href").ShouldBe("/rest");
    }

    [Fact]
    public void DeveDesabilitarOsItensEmBreve_QuandoRenderizarOMenu()
    {
        Tela.Preparar(this, "Development", LinksDoDesenvolvimento);

        var menu = Render<MenuLateral>();

        string[] emBreve = ["Sincronizações", "Lotes", "Exportações", "Hangfire", "Usuários"];
        foreach (var item in emBreve.Select(nome => Link(menu, nome + " em breve")))
        {
            item.HasAttribute("href").ShouldBeFalse();
            item.ClassList.ShouldContain("mud-nav-link-disabled");
            item.GetAttribute("tabindex").ShouldBe("-1");
            item.QuerySelector(".em-breve").ShouldNotBeNull().TextContent.ShouldBe("em breve");
        }

        Link(menu, "Status").ClassList.ShouldNotContain("mud-nav-link-disabled");
    }

    [Fact]
    public void DeveMostrarOSwagger_QuandoOAmbienteForDevelopment()
    {
        Tela.Preparar(this, "Development");

        var menu = Render<MenuLateral>();

        Link(menu, "Swagger").GetAttribute("href").ShouldBe("/swagger");
    }

    [Fact]
    public void DeveEsconderOSwagger_QuandoOAmbienteNaoForDevelopment()
    {
        // Só existem Development e Production; um ambiente com outro nome também fica sem o Swagger.
        string[] ambientes = ["Production", "QA"];

        foreach (var ambiente in ambientes)
        {
            using var contexto = new BunitContext();
            Tela.Preparar(contexto, ambiente, ("Grafana", "https://grafana.exemplo.com/d/hub"));

            var menu = contexto.Render<MenuLateral>();

            Textos(menu).ShouldNotContain("Swagger");
            menu.FindAll("a[href='/swagger']").ShouldBeEmpty();
            Secoes(menu).Last().ShouldBe("Ferramentas: Grafana");
        }
    }

    [Fact]
    public void DeveMostrarOsLinksDeObservabilidadeEmNovaAba_QuandoHouverLinks()
    {
        Tela.Preparar(this, "Development", ("Grafana", "https://grafana.exemplo.com/d/hub"), ("Painel do Aspire", "https://localhost:17044"));

        var menu = Render<MenuLateral>();

        var externos = menu.FindAll("a[target]");
        externos.Select(link => (Texto(link), link.GetAttribute("href"))).ShouldBe(
        [
            ("Grafana", "https://grafana.exemplo.com/d/hub"),
            ("Painel do Aspire", "https://localhost:17044"),
        ]);
        externos.ShouldAllBe(link => link.GetAttribute("target") == "_blank" && link.GetAttribute("rel") == "noopener noreferrer");
    }

    [Fact]
    public void DeveOmitirOsLinksDeObservabilidade_QuandoNaoHouverLinks()
    {
        Tela.Preparar(this, "Development");
        using var producao = new BunitContext();
        Tela.Preparar(producao, "Production");

        var menu = Render<MenuLateral>();
        var menuDaProducao = producao.Render<MenuLateral>();

        menu.FindAll("a[target]").ShouldBeEmpty();
        Secoes(menu).Last().ShouldBe("Ferramentas: Swagger");
        // Em produção, sem Swagger e sem links, a seção Ferramentas fica vazia e some.
        menuDaProducao.FindAll(".menu-secao").Select(secao => secao.TextContent).ShouldBe(["Monitoramento", "Integrações", "Operação", "Administração"]);
    }

    // "Seção: item, item", com os itens que vêm logo depois do título de cada seção.
    private static List<string> Secoes(IRenderedComponent<MenuLateral> menu) =>
        menu.FindAll(".menu-secao")
            .Select(secao => secao.TextContent + ": "
                + string.Join(", ", secao.NextElementSibling.ShouldNotBeNull().QuerySelectorAll(".mud-nav-link").Select(Texto)))
            .ToList();

    private static List<string> Textos(IRenderedComponent<MenuLateral> menu) => menu.FindAll(".mud-nav-link").Select(Texto).ToList();

    private static IElement Link(IRenderedComponent<MenuLateral> menu, string texto) =>
        menu.FindAll(".mud-nav-link").Single(link => Texto(link) == texto);

    private static string Texto(IElement link) => string.Join(' ', link.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
