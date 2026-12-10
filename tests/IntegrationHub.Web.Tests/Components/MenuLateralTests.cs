using AngleSharp.Dom;
using Bunit;
using IntegrationHub.Web.Authentication;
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
        Entrar(this, admin: true);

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
        Entrar(this, admin: true);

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
    public void DeveMostrarOSwagger_QuandoOAmbienteForDevelopmentOuProduction()
    {
        string[] ambientes = ["Development", "Production"];

        foreach (var ambiente in ambientes)
        {
            using var contexto = new BunitContext();
            Tela.Preparar(contexto, ambiente, ("Grafana", "https://grafana.exemplo.com/d/hub"));
            Entrar(contexto, admin: true);

            var menu = contexto.Render<MenuLateral>();

            Link(menu, "Swagger").GetAttribute("href").ShouldBe("/swagger");
            Secoes(menu).Last().ShouldBe("Ferramentas: Swagger, Grafana");
        }
    }

    [Fact]
    public void DeveMostrarOsLinksDeObservabilidadeEmNovaAba_QuandoHouverLinks()
    {
        Tela.Preparar(this, "Development", ("Grafana", "https://grafana.exemplo.com/d/hub"), ("Painel do Aspire", "https://localhost:17044"));
        Entrar(this, admin: true);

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
    public void DeveAbrirOPainelDoAspireJaAutenticado_QuandoOLinkTrouxerOToken()
    {
        Tela.Preparar(this, "Development", ("Painel do Aspire", "https://localhost:17044/login?t=token-de-teste"));
        Entrar(this, admin: true);

        var menu = Render<MenuLateral>();

        var painel = Link(menu, "Painel do Aspire");
        painel.GetAttribute("href").ShouldBe("https://localhost:17044/login?t=token-de-teste");
        painel.GetAttribute("target").ShouldBe("_blank");
        painel.GetAttribute("rel").ShouldBe("noopener noreferrer");
    }

    [Fact]
    public void DeveOmitirOsLinksDeObservabilidade_QuandoNaoHouverLinks()
    {
        Tela.Preparar(this, "Development");
        Entrar(this, admin: true);

        var menu = Render<MenuLateral>();

        menu.FindAll("a[target]").ShouldBeEmpty();
        Secoes(menu).Last().ShouldBe("Ferramentas: Swagger");
    }

    [Fact]
    public void DeveDesabilitarAsFerramentasSemEnderecoNemToken_QuandoOUsuarioNaoTiverHubAdmin()
    {
        Tela.Preparar(this, "Development", ("Painel do Aspire", "https://localhost:17044/login?t=token-de-teste"));
        Entrar(this, admin: false);

        var menu = Render<MenuLateral>();

        Secoes(menu).Last().ShouldBe("Ferramentas: Swagger, Painel do Aspire");
        foreach (var item in new[] { Link(menu, "Swagger"), Link(menu, "Painel do Aspire") })
        {
            item.HasAttribute("href").ShouldBeFalse();
            item.ClassList.ShouldContain("mud-nav-link-disabled");
        }

        menu.Markup.ShouldNotContain("token-de-teste");
        menu.Markup.ShouldNotContain("/swagger");
        Link(menu, "Status").GetAttribute("href").ShouldBe("/rest");
    }

    private static void Entrar(BunitContext contexto, bool admin)
    {
        var autorizacao = contexto.AddAuthorization();
        autorizacao.SetAuthorized(admin ? "admin.teste" : "consulta.teste");
        if (admin)
            autorizacao.SetPolicies(Politicas.HubAdmin);
    }

    // "Seção: item, item", com os itens que vêm logo depois do título de cada seção.
    private static List<string> Secoes(IRenderedComponent<MenuLateral> menu) =>
        menu.FindAll(".menu-secao")
            .Select(secao => secao.TextContent + ": "
                + string.Join(", ", secao.NextElementSibling.ShouldNotBeNull().QuerySelectorAll(".mud-nav-link").Select(Texto)))
            .ToList();

    private static IElement Link(IRenderedComponent<MenuLateral> menu, string texto) =>
        menu.FindAll(".mud-nav-link").Single(link => Texto(link) == texto);

    private static string Texto(IElement link) => string.Join(' ', link.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
