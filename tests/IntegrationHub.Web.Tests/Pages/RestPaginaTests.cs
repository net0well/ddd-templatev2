using System.Net;
using System.Net.Sockets;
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
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Net.Http.Headers;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace IntegrationHub.Web.Tests.Pages;

// A página no circuito (bUnit, com a consulta falsa e o relógio do teste, atualização a cada 30 s) e no host do Web (a
// pré-renderização, com a sessão de teste e a Api falsa).
public sealed class RestPaginaTests : BunitContext
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 9, 23, 40, 12, TimeSpan.Zero);

    private const string RespostaDaApi = """
        {
          "aplicacao": "IntegrationHub",
          "ambiente": "Production",
          "versao": "1.0.0+0de3ba1",
          "dataDaVersao": "2026-12-09T21:14:03+00:00",
          "dependencias": [
            { "nome": "PostgreSQL", "situacao": "Conectado", "tempoDeRespostaEmMs": 12 },
            { "nome": "RabbitMQ", "situacao": "Conectado", "tempoDeRespostaEmMs": 8 },
            { "nome": "Keycloak", "situacao": "Conectado", "tempoDeRespostaEmMs": 41 }
          ],
          "conectores": [ "Salesforce" ]
        }
        """;

    private readonly Infraestrutura _infraestrutura;
    private readonly FakeTimeProvider _relogio = new(Agora);
    private readonly ConsultaFalsa _consulta = new();

    public RestPaginaTests(Infraestrutura infraestrutura)
    {
        _infraestrutura = infraestrutura;
        // Antes do MudBlazor, que registra o relógio do sistema quando não há outro.
        Services.AddSingleton<TimeProvider>(_relogio);
        Tela.Preparar(this, "Development", ("Painel do Aspire", "https://localhost:17044"));
        Services.AddSingleton<IConsultaDeStatus>(_consulta);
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
        _consulta.Responder(new ResultadoDaConsulta(SituacaoDaConsulta.ApiIndisponivel, null, Agora));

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
        _consulta.Responder(new ResultadoDaConsulta(SituacaoDaConsulta.ApiIndisponivel, null, Agora));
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
        _consulta.Responder(new ResultadoDaConsulta(SituacaoDaConsulta.SessaoEncerrada, null, Agora.AddSeconds(30)));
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

    [Fact]
    public async Task DeveNaoMostrarTokens_QuandoRenderizarARest()
    {
        using var api = ApiFalsa(200, RespostaDaApi);

        var html = await RestNoHostAsync(api.Url!);

        html.ShouldContain("Status da aplicação");
        html.ShouldContain("1.0.0+0de3ba1");
        html.ShouldContain("PostgreSQL");
        html.ShouldContain("\"type\":\"server\"");
        html.ShouldNotContain(SessaoDeTeste.AccessToken);
        html.ShouldNotContain(SessaoDeTeste.RefreshToken);
        html.ShouldNotContain(SessaoDeTeste.IdToken);
        // O token foi usado, mas só entre o Web e a Api.
        api.LogEntries.ShouldHaveSingleItem().RequestMessage.ShouldNotBeNull().Headers!["Authorization"]
            .ShouldBe(["Bearer " + SessaoDeTeste.AccessToken]);
    }

    [Fact]
    public async Task DeveNaoMostrarDetalheInterno_QuandoAApiFalhar()
    {
        const string DetalheInterno =
            "Npgsql.NpgsqlException (0x80004005): password authentication failed for user \"integrationhub\" (Host=postgres;Port=5432)";
        using var apiComErro = ApiFalsa(500, DetalheInterno);
        var portaFechada = PortaFechada();

        var comErro = await RestNoHostAsync(apiComErro.Url!);
        var recusada = await RestNoHostAsync($"http://127.0.0.1:{portaFechada}");

        foreach (var html in new[] { comErro, recusada })
        {
            html.ShouldContain("Não foi possível consultar a Api. Nova tentativa em 30 s.");
            html.ShouldContain("Atualizar agora");
            html.ShouldNotContain("Npgsql");
            html.ShouldNotContain("password");
            html.ShouldNotContain("Port=5432");
            html.ShouldNotContain("HttpRequestException");
            html.ShouldNotContain("127.0.0.1");
            html.ShouldNotContain(":" + portaFechada);
        }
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

    private static ResultadoDaConsulta Respondida(DateTimeOffset verificadoEm, params (string Nome, string Situacao, long Tempo)[] dependencias)
    {
        var lista = dependencias.Length == 0
            ? [new("PostgreSQL", "Conectado", 12), new("RabbitMQ", "Conectado", 8), new("Keycloak", "Conectado", 41)]
            : dependencias.Select(dependencia => new DependenciaDaApi(dependencia.Nome, dependencia.Situacao, dependencia.Tempo)).ToList();

        return new ResultadoDaConsulta(SituacaoDaConsulta.Ok,
            new StatusDaApi("IntegrationHub", "Production", "1.0.0+0de3ba1", new DateTimeOffset(2026, 12, 9, 21, 14, 3, TimeSpan.Zero),
                lista, ["Salesforce"]),
            verificadoEm);
    }

    // GET /rest como o navegador, com o cookie da sessão de teste; a página responde 200 mesmo com a Api fora.
    private async Task<string> RestNoHostAsync(string urlDaApi)
    {
        await using var host = await WebDeTeste.IniciarAsync(_infraestrutura, builder => builder.UseSetting("Api:UrlBase", urlDaApi));
        var sessao = SessaoDeTeste.Cookie(host, "admin.teste", SessaoDeTeste.SoHubAdmin);

        var resultado = await host.Scenario(cenario =>
        {
            cenario.Get.Url("/rest");
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.StatusCodeShouldBe(200);
        });

        // A pré-renderização codifica acentos e sinais ("&#xE3;"); o teste lê o texto como o navegador mostra.
        return WebUtility.HtmlDecode(await resultado.ReadAsTextAsync());
    }

    private static WireMockServer ApiFalsa(int status, string corpo)
    {
        var api = WireMockServer.Start();
        api.Given(Request.Create().WithPath("/api/v1/status").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(status).WithHeader("Content-Type", "application/json").WithBody(corpo));

        return api;
    }

    // Porta livre que ninguém escuta: a conexão é recusada.
    private static int PortaFechada()
    {
        using var ouvinte = new TcpListener(IPAddress.Loopback, 0);
        ouvinte.Start();
        var porta = ((IPEndPoint)ouvinte.LocalEndpoint).Port;
        ouvinte.Stop();

        return porta;
    }
}
