using System.Text.RegularExpressions;
using Bunit;
using IntegrationHub.Web.Components.Tema;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Http;
using MudBlazor;
using MudBlazor.Services;

namespace IntegrationHub.Web.Tests.Components;

public sealed class SeletorDeTemaTests : BunitContext
{
    private const string TemaDoSistema = "mudThemeProvider.isDarkMode";
    private const string GravarCookie = "temaDoIntegrationHub.gravar";
    private const string FundoClaro = "rgba(242,243,245,1)";
    private const string FundoEscuro = "rgba(15,17,19,1)";

    public SeletorDeTemaTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
        Render<MudPopoverProvider>();
    }

    [Fact]
    public async Task DeveUsarOTemaDoSistema_QuandoNaoHouverEscolha()
    {
        // Na visita anterior o sistema estava claro; agora está escuro.
        var temaDoSistema = JSInterop.Setup<bool>(TemaDoSistema);

        var seletor = Renderizar("tema-sistema=claro");
        var antesDeLerOSistema = CorDeFundo(seletor);
        temaDoSistema.SetResult(true);
        AguardarOAcompanhamentoDoSistema(seletor, acompanhando: true);
        seletor.WaitForAssertion(() => CorDeFundo(seletor).ShouldBe(FundoEscuro));
        await TrocarOTemaDoSistemaAsync(seletor, escuro: false);
        seletor.WaitForAssertion(() => CookiesGravados().Count.ShouldBe(2));
        var depoisDaTrocaDoSistema = CorDeFundo(seletor);

        antesDeLerOSistema.ShouldBe(FundoClaro);
        depoisDaTrocaDoSistema.ShouldBe(FundoClaro);
        CookiesGravados().ShouldBe([("tema-sistema", "escuro"), ("tema-sistema", "claro")]);
    }

    [Fact]
    public async Task DeveTrocarEGuardarOTema_QuandoUsarOBotao()
    {
        JSInterop.Setup<bool>(TemaDoSistema).SetResult(false);
        var seletor = Renderizar("");
        AguardarOAcompanhamentoDoSistema(seletor, acompanhando: true);
        var antesDoClique = CorDeFundo(seletor);

        await seletor.Find("button[aria-label='Trocar tema']").ClickAsync(new MouseEventArgs());
        var depoisDoClique = CorDeFundo(seletor);
        AguardarOAcompanhamentoDoSistema(seletor, acompanhando: false);
        await TrocarOTemaDoSistemaAsync(seletor, escuro: false);
        var depoisDaTrocaDoSistema = CorDeFundo(seletor);
        // Próxima visita do mesmo navegador, com os cookies gravados e o sistema ainda claro.
        var proximaVisita = Renderizar(string.Join("; ", CookiesGravados().Select(cookie => $"{cookie.Nome}={cookie.Valor}")));

        antesDoClique.ShouldBe(FundoClaro);
        depoisDoClique.ShouldBe(FundoEscuro);
        depoisDaTrocaDoSistema.ShouldBe(FundoEscuro);
        CorDeFundo(proximaVisita).ShouldBe(FundoEscuro);
        CookiesGravados().ShouldBe([("tema-sistema", "claro"), ("tema", "escuro")]);
    }

    private IRenderedComponent<SeletorDeTema> Renderizar(string cookies)
    {
        var contexto = new DefaultHttpContext();
        contexto.Request.Headers.Cookie = cookies;

        return Render<SeletorDeTema>(parametros => parametros.AddCascadingValue(PreferenciaDeTema.DosCookies(contexto.Request.Cookies)));
    }

    // Cor de fundo da página que o tema põe no CSS: #F2F3F5 no claro e #0F1113 no escuro.
    private static string CorDeFundo(IRenderedComponent<SeletorDeTema> seletor) =>
        Regex.Match(seletor.Markup, "--mud-palette-background: ([^;]+);").Groups[1].Value;

    private List<(string Nome, string Valor)> CookiesGravados() =>
        JSInterop.Invocations.ToList()
            .Where(chamada => chamada.Identifier == GravarCookie)
            .Select(chamada => ((string)chamada.Arguments[0]!, (string)chamada.Arguments[1]!))
            .ToList();

    // O script do MudBlazor só avisa a troca do tema do sistema enquanto o acompanha (depois de watchDarkMode e antes de
    // stopWatchingDarkMode).
    private async Task TrocarOTemaDoSistemaAsync(IRenderedComponent<SeletorDeTema> seletor, bool escuro)
    {
        if (!AcompanhandoOSistema())
            return;

        var provedor = seletor.FindComponent<MudThemeProvider>();
        await provedor.InvokeAsync(() => provedor.Instance.SystemDarkModeChangedAsync(escuro));
    }

    // O componente termina de ligar ou desligar o acompanhamento depois da renderização; o teste espera esse fim.
    private void AguardarOAcompanhamentoDoSistema(IRenderedComponent<SeletorDeTema> seletor, bool acompanhando) =>
        seletor.WaitForAssertion(() =>
        {
            AcompanhandoOSistema().ShouldBe(acompanhando);
            CookiesGravados().ShouldContain(cookie => cookie.Nome == "tema-sistema");
        });

    private bool AcompanhandoOSistema() =>
        JSInterop.Invocations.ToList().LastOrDefault(chamada =>
            chamada.Identifier is "mudThemeProvider.watchDarkMode" or "mudThemeProvider.stopWatchingDarkMode")
            .Identifier == "mudThemeProvider.watchDarkMode";
}
