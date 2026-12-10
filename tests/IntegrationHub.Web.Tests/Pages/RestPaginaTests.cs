using AngleSharp.Dom;
using Bunit;
using Bunit.TestDoubles;
using IntegrationHub.Web.Components.Layout;
using IntegrationHub.Web.Components.Pages;
using IntegrationHub.Web.Options;
using IntegrationHub.Web.Status;
using IntegrationHub.Web.Tests.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace IntegrationHub.Web.Tests.Pages;

// A página no circuito (bUnit, com a consulta falsa e o relógio do teste, atualização a cada 30 s).
public sealed class RestPaginaTests : BunitContext
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 9, 23, 40, 12, TimeSpan.Zero);

    private readonly FakeTimeProvider _relogio = new(Agora);
    private readonly ConsultaFalsa _consulta = new();

    public RestPaginaTests()
    {
        // Antes do MudBlazor, que registra o relógio do sistema quando não há outro.
        Services.AddSingleton<TimeProvider>(_relogio);
        Tela.Preparar(this, "Development", ("Painel do Aspire", "https://localhost:17044"));
        Services.AddSingleton<IStatusService>(_consulta);
        Services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new StatusOptions { IntervaloDeAtualizacao = TimeSpan.FromSeconds(30) }));
        AddAuthorization().SetAuthorized("admin.teste");
        SetRendererInfo(new RendererInfo("Server", isInteractive: true));
    }

    [Fact]
    public async Task DeveConsultarNaHora_QuandoUsarAtualizarAgora()
    {
        _consulta.Responder(Respondida(Agora));
        var segunda = _consulta.ResponderDepois();
        var tela = Renderizar();
        tela.WaitForAssertion(() => UltimaVerificacao(tela).ShouldBe("09/12/2026 23:40:12 UTC"));

        var clique = Botao(tela).ClickAsync(new MouseEventArgs());
        tela.WaitForAssertion(() => _consulta.Consultas.ShouldBe(2));
        tela.WaitForAssertion(() => Texto(Botao(tela)).ShouldBe("Atualizando..."));
        var desabilitadoDuranteAConsulta = Botao(tela).HasAttribute("disabled");
        var barrasDuranteAConsulta = tela.FindAll(".progresso").Count;
        await Botao(tela).ClickAsync(new MouseEventArgs());
        var consultasDepoisDoSegundoClique = _consulta.Consultas;
        segunda.SetResult(Respondida(Agora.AddSeconds(8)));
        await clique;
        tela.WaitForAssertion(() => UltimaVerificacao(tela).ShouldBe("09/12/2026 23:40:20 UTC"));

        desabilitadoDuranteAConsulta.ShouldBeTrue();
        barrasDuranteAConsulta.ShouldBe(1);
        // Uma consulta por vez: o segundo clique, com a primeira em andamento, não consultou.
        consultasDepoisDoSegundoClique.ShouldBe(2);
        Texto(Botao(tela)).ShouldBe("Atualizar agora");
        Botao(tela).HasAttribute("disabled").ShouldBeFalse();
        tela.FindAll(".progresso").ShouldBeEmpty();
        Navegacao().History.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveConsultarDeNovo_QuandoPassarOIntervalo()
    {
        _consulta.Responder(Respondida(Agora));
        _consulta.Responder(Respondida(Agora.AddSeconds(30)));
        var tela = Renderizar();
        tela.WaitForAssertion(() => UltimaVerificacao(tela).ShouldBe("09/12/2026 23:40:12 UTC"));

        _relogio.Advance(TimeSpan.FromSeconds(29));
        await Renderer.Dispatcher.InvokeAsync(() => { });
        var antesDoIntervalo = _consulta.Consultas;
        _relogio.Advance(TimeSpan.FromSeconds(1));
        tela.WaitForAssertion(() => UltimaVerificacao(tela).ShouldBe("09/12/2026 23:40:42 UTC"));

        antesDoIntervalo.ShouldBe(1);
        _consulta.Consultas.ShouldBe(2);
        Texto(tela.Find(".verificacao")).ShouldEndWith("Atualização automática a cada 30 s");
        // As duas verificações entraram no histórico da aba, sem recarregar a página.
        tela.FindAll(".historico-linha").First().QuerySelectorAll(".celula").Length.ShouldBe(2);
        Navegacao().History.ShouldBeEmpty();
    }

    [Fact]
    public void DeveMostrarOAvisoDeApiIndisponivel_QuandoAConsultaFalhar()
    {
        _consulta.Responder(new ResultadoConsulta(SituacaoConsulta.ApiIndisponivel, null, Agora));

        var tela = Renderizar();
        tela.WaitForAssertion(() => tela.FindAll(".aviso").Count.ShouldBe(1));

        var aviso = tela.Find(".aviso");
        Texto(aviso).ShouldBe("Não foi possível consultar a Api. Nova tentativa em 30 s.");
        aviso.ClassList.ShouldContain("mud-alert-outlined-error");
        // O resto da tela continua: hora da verificação, "Atualizar agora", usuário, "Sair" e menu.
        UltimaVerificacao(tela).ShouldBe("09/12/2026 23:40:12 UTC");
        Texto(Botao(tela)).ShouldBe("Atualizar agora");
        Botao(tela).HasAttribute("disabled").ShouldBeFalse();
        tela.Find(".barra .usuario-nome").TextContent.ShouldBe("admin.teste");
        tela.Find(".barra .mud-menu-activator").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        tela.WaitForAssertion(() => Texto(tela.Find("form.sair button")).ShouldBe("Sair"));
        tela.FindAll(".menu .mud-nav-link").Select(Texto).ShouldContain("Status");
        Texto(tela.Find(".vazio")).ShouldBe("Sem dados: a Api não respondeu na última verificação.");
    }

    [Fact]
    public void DeveMostrarOAvisoDeDependenciaComErro_QuandoUmaDependenciaFalhar()
    {
        _consulta.Responder(Respondida(Agora, ("PostgreSQL", "Conectado", 12), ("RabbitMQ", "Erro", 3002), ("Keycloak", "Conectado", 41)));

        var tela = Renderizar();
        tela.WaitForAssertion(() => tela.FindAll(".aviso").Count.ShouldBe(1));

        var aviso = tela.Find(".aviso");
        Texto(aviso).ShouldBe("1 dependência com erro: RabbitMQ.");
        aviso.ClassList.ShouldContain("mud-alert-outlined-warning");
    }

    [Fact]
    public void DeveVoltarAMostrarOStatus_QuandoAApiVoltar()
    {
        _consulta.Responder(new ResultadoConsulta(SituacaoConsulta.ApiIndisponivel, null, Agora));
        _consulta.Responder(Respondida(Agora.AddSeconds(30)));
        var tela = Renderizar();
        tela.WaitForAssertion(() => tela.FindAll(".aviso").Count.ShouldBe(1));

        _relogio.Advance(TimeSpan.FromSeconds(30));
        tela.WaitForAssertion(() => tela.FindAll(".aviso").ShouldBeEmpty());

        UltimaVerificacao(tela).ShouldBe("09/12/2026 23:40:42 UTC");
        Campo(tela, "Aplicação").ShouldBe("IntegrationHub");
        Campo(tela, "Situação geral").ShouldBe("Operacional");
        tela.FindAll("tbody tr").Select(linha => Texto(linha.QuerySelector("td")!)).ShouldBe(["PostgreSQL", "RabbitMQ", "Keycloak"]);
        tela.FindAll(".vazio").ShouldBeEmpty();
    }

    [Fact]
    public void DeveIrParaOLogin_QuandoASessaoAcabar()
    {
        _consulta.Responder(Respondida(Agora));
        _consulta.Responder(new ResultadoConsulta(SituacaoConsulta.SessaoEncerrada, null, Agora.AddSeconds(30)));
        var tela = Renderizar();
        tela.WaitForAssertion(() => UltimaVerificacao(tela).ShouldBe("09/12/2026 23:40:12 UTC"));

        _relogio.Advance(TimeSpan.FromSeconds(30));
        tela.WaitForAssertion(() => Navegacao().History.ShouldNotBeEmpty());

        var ida = Navegacao().History.ShouldHaveSingleItem();
        ida.Uri.ShouldBe("authentication/login?returnUrl=%2Frest");
        ida.Options.ForceLoad.ShouldBeTrue();
        Navegacao().Uri.ShouldBe("http://localhost/authentication/login?returnUrl=%2Frest");
    }

    [Fact]
    public async Task DevePararDeConsultar_QuandoOCircuitoTerminar()
    {
        _consulta.Responder(Respondida(Agora));
        _consulta.Responder(Respondida(Agora.AddSeconds(30)));
        var tela = Renderizar();
        _relogio.Advance(TimeSpan.FromSeconds(30));
        tela.WaitForAssertion(() => UltimaVerificacao(tela).ShouldBe("09/12/2026 23:40:42 UTC"));

        await DisposeComponentsAsync();
        _relogio.Advance(TimeSpan.FromMinutes(5));
        // Qualquer consulta que o tempo vencido disparasse já teria começado quando esta tarefa rodar.
        await Renderer.Dispatcher.InvokeAsync(() => { });

        _consulta.Consultas.ShouldBe(2);
    }

    [Fact]
    public async Task DeveCancelarAConsultaEmAndamento_QuandoOCircuitoTerminar()
    {
        _consulta.Responder(Respondida(Agora));
        var tela = Renderizar();
        _relogio.Advance(TimeSpan.FromSeconds(30));
        tela.WaitForAssertion(() => _consulta.Consultas.ShouldBe(2));
        var emAndamento = _consulta.UltimoCancelamento;
        var canceladaAntesDoFim = emAndamento.IsCancellationRequested;

        await DisposeComponentsAsync();

        canceladaAntesDoFim.ShouldBeFalse();
        emAndamento.IsCancellationRequested.ShouldBeTrue();
    }

    private IRenderedComponent<MainLayout> Renderizar() =>
        Render<MainLayout>(parametros => parametros.Add(layout => layout.Body, (RenderFragment)(conteudo =>
        {
            conteudo.OpenComponent<Rest>(0);
            conteudo.CloseComponent();
        })));

    private BunitNavigationManager Navegacao() => Services.GetRequiredService<BunitNavigationManager>();

    private static IElement Botao(IRenderedComponent<MainLayout> tela) => tela.Find(".cabecalho-acoes button");

    private static string UltimaVerificacao(IRenderedComponent<MainLayout> tela) => Texto(tela.Find(".verificacao strong"));

    private static string Campo(IRenderedComponent<MainLayout> tela, string nome) =>
        Texto(tela.FindAll(".campos > div").Single(campo => Texto(campo.QuerySelector("dt")!) == nome).QuerySelector("dd")!);

    private static string Texto(IElement elemento) =>
        string.Join(' ', elemento.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static ResultadoConsulta Respondida(DateTimeOffset verificadoEm, params (string Nome, string Situacao, long Tempo)[] dependencias)
    {
        var lista = dependencias.Length == 0
            ? [new("PostgreSQL", "Conectado", 12), new("RabbitMQ", "Conectado", 8), new("Keycloak", "Conectado", 41)]
            : dependencias.Select(dependencia => new DependenciaDto(dependencia.Nome, dependencia.Situacao, dependencia.Tempo)).ToList();

        return new ResultadoConsulta(SituacaoConsulta.Ok,
            new StatusDto("IntegrationHub", "Production", "1.0.0+0de3ba1", new DateTimeOffset(2026, 12, 9, 21, 14, 3, TimeSpan.Zero),
                lista, ["Salesforce"]),
            verificadoEm);
    }
}
