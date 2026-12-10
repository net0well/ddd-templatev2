using AngleSharp.Dom;
using Bunit;
using IntegrationHub.Web.Components.Status;
using IntegrationHub.Web.Status;
using MudBlazor.Interop;
using MudBlazor.Services;

namespace IntegrationHub.Web.Tests.Components;

// Verificações a cada 30 s desde 23:10:30 UTC; os painéis mostram o que o PainelStatus e o HistoricoSessao dão.
public sealed class PaineisTests : BunitContext
{
    private static readonly DateTimeOffset Inicio = new(2026, 12, 9, 23, 10, 30, TimeSpan.Zero);
    private static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(30);

    public PaineisTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
    }

    [Fact]
    public void DeveMostrarOResumoDaVerificacao_QuandoAApiResponder()
    {
        var (painel, historico) = Sessao(
            Respondida(0, Conectada("PostgreSQL", 12), Conectada("RabbitMQ", 8), Conectada("Keycloak", 41)),
            Respondida(1, Conectada("PostgreSQL", 10), ComErro("RabbitMQ", 3002), Conectada("Keycloak", 40)));

        var resumo = Render<PainelResumo>(parametros => parametros
            .Add(componente => componente.Painel, painel)
            .Add(componente => componente.Historico, historico));

        resumo.Find(".painel-titulo").TextContent.ShouldBe("Resumo");
        Campos(resumo.Find(".resumo")).ShouldBe(
        [
            "Aplicação: IntegrationHub",
            "Ambiente: Produção (Production)",
            "Versão: 1.0.0+0de3ba1",
            "Data da versão: 09/12/2026 21:14:03 UTC",
            "Conectores: Salesforce",
            "Situação geral: Degradado",
            "Dependências: 2 de 3 conectadas",
            "Disponibilidade na sessão: 50% (1 de 2 verificações)",
            "Tempo médio de resposta: 519 ms",
            "Verificações na sessão: 2 (desde 23:10:30 UTC)",
        ]);
        resumo.Find(".situacao").ClassList.ShouldContain("situacao-atencao");
    }

    [Fact]
    public void DeveMostrarAVersaoCurtaComACompletaNoTitle_QuandoRenderizarOResumo()
    {
        const string VersaoCompleta = "1.0.0+5a613dc786a3f0e1b2c3d4e5f60718293a4b5c6d";
        var verificacao = Respondida(0, Conectada("PostgreSQL", 12));
        var (painel, historico) = Sessao(verificacao with { Status = verificacao.Status! with { Versao = VersaoCompleta } });

        var resumo = Render<PainelResumo>(parametros => parametros
            .Add(componente => componente.Painel, painel)
            .Add(componente => componente.Historico, historico));

        var versao = resumo.FindAll(".campos > div").Single(campo => Texto(campo.QuerySelector("dt")!) == "Versão").QuerySelector("dd")!;
        Texto(versao).ShouldBe("1.0.0+5a613dc");
        versao.GetAttribute("title").ShouldBe(VersaoCompleta);
    }

    [Fact]
    public void DeveMostrarTracoNosCamposDaApi_QuandoAApiNaoResponderNaVerificacaoAtual()
    {
        var (painel, historico) = Sessao(
            Respondida(0, Conectada("PostgreSQL", 12), Conectada("RabbitMQ", 8)),
            Respondida(1, Conectada("PostgreSQL", 10), Conectada("RabbitMQ", 6)),
            ApiSemResposta(2));

        var resumo = Render<PainelResumo>(parametros => parametros
            .Add(componente => componente.Painel, painel)
            .Add(componente => componente.Historico, historico));

        Campos(resumo.Find(".resumo")).ShouldBe(
        [
            "Aplicação: —",
            "Ambiente: —",
            "Versão: —",
            "Data da versão: —",
            "Conectores: —",
            "Situação geral: Indisponível",
            "Dependências: —",
            "Disponibilidade na sessão: 66,7% (2 de 3 verificações)",
            "Tempo médio de resposta: —",
            "Verificações na sessão: 3 (desde 23:10:30 UTC)",
        ]);
        resumo.Find(".situacao").ClassList.ShouldContain("situacao-erro");
    }

    [Fact]
    public void DeveMostrarASituacaoOperacional_QuandoTodasAsDependenciasEstiveremConectadas()
    {
        var (painel, historico) = Sessao(Respondida(0, Conectada("PostgreSQL", 12), Conectada("RabbitMQ", 8)));

        var resumo = Render<PainelResumo>(parametros => parametros
            .Add(componente => componente.Painel, painel)
            .Add(componente => componente.Historico, historico));

        var situacao = resumo.Find(".situacao");
        situacao.TextContent.ShouldBe("Operacional");
        situacao.ClassList.ShouldContain("situacao-ok");
    }

    [Fact]
    public void DeveListarAsDependenciasComSituacaoTempoEDisponibilidade_QuandoAApiResponder()
    {
        var (painel, historico) = Sessao(
            Respondida(0, Conectada("PostgreSQL", 12), Conectada("RabbitMQ", 8), Conectada("Keycloak", 41)),
            Respondida(1, Conectada("PostgreSQL", 10), ComErro("RabbitMQ", 3002), Conectada("Keycloak", 40)));

        var tabela = Render<TabelaDependencias>(parametros => parametros
            .Add(componente => componente.Painel, painel)
            .Add(componente => componente.Historico, historico));

        tabela.Find(".painel-titulo").TextContent.ShouldBe("Dependências");
        tabela.FindAll("thead th").Select(Texto).ShouldBe(["Dependência", "Situação", "Tempo", "Disponibilidade"]);
        tabela.FindAll("tbody tr").Select(linha => string.Join(" | ", linha.QuerySelectorAll("td").Select(Texto))).ShouldBe(
        [
            "PostgreSQL | Conectado | 10 ms | 100%",
            "RabbitMQ | Erro | 3002 ms | 50%",
            "Keycloak | Conectado | 40 ms | 100%",
        ]);
        tabela.FindAll("tbody .situacao").Select(situacao => situacao.ClassList.Last())
            .ShouldBe(["situacao-ok", "situacao-erro", "situacao-ok"]);
    }

    [Fact]
    public void DeveAvisarQueNaoHaDados_QuandoAApiNaoResponderNaVerificacaoAtual()
    {
        var (painel, historico) = Sessao(Respondida(0, Conectada("PostgreSQL", 12)), ApiSemResposta(1));

        var tabela = Render<TabelaDependencias>(parametros => parametros
            .Add(componente => componente.Painel, painel)
            .Add(componente => componente.Historico, historico));

        tabela.Find(".vazio").TextContent.ShouldBe("Sem dados: a Api não respondeu na última verificação.");
        tabela.FindAll("table").ShouldBeEmpty();
    }

    [Fact]
    public void DeveDesenharUmaLinhaPorDependenciaComAHora_QuandoMontarOGrafico()
    {
        var (status, historico) = Sessao(
            Respondida(0, Conectada("PostgreSQL", 12), Conectada("RabbitMQ", 8)),
            ApiSemResposta(1),
            Respondida(2, Conectada("PostgreSQL", 10), ComErro("RabbitMQ", 3002)));
        // O gráfico se desenha depois de o navegador informar o tamanho do quadro.
        JSInterop.Setup<ElementSize>("mudObserveElementSize", _ => true).SetResult(new ElementSize { Width = 700, Height = 300 });

        var grafico = Render<GraficoTempoResposta>(parametros => parametros
            .Add(componente => componente.Historico, historico)
            .Add(componente => componente.Janela, status.JanelaDoHistorico));
        grafico.WaitForAssertion(() => grafico.FindAll(".mud-chart-legend-item").Count.ShouldBe(2));

        grafico.Find(".painel-titulo").TextContent.ShouldBe("Tempo de resposta (ms) · últimos 30 min desta aba");
        grafico.FindAll(".mud-chart-legend-item").Select(Texto).ShouldBe(["PostgreSQL", "RabbitMQ"]);
        grafico.FindAll(".mud-charts-line-series path.mud-chart-line").Count.ShouldBe(2);
        grafico.FindAll(".mud-charts-xaxis text").Select(Texto).First().ShouldBe("23:10");
    }

    [Fact]
    public void DeveDesenharOGraficoSemLinhas_QuandoAApiNuncaTiverRespondido()
    {
        var (status, historico) = Sessao(ApiSemResposta(0));
        JSInterop.Setup<ElementSize>("mudObserveElementSize", _ => true).SetResult(new ElementSize { Width = 700, Height = 300 });

        var grafico = Render<GraficoTempoResposta>(parametros => parametros
            .Add(componente => componente.Historico, historico)
            .Add(componente => componente.Janela, status.JanelaDoHistorico));

        // Sem resposta nenhuma, o aviso fica no lugar do gráfico (nem a grade aparece).
        Texto(grafico.Find(".vazio")).ShouldBe("Sem dados: a Api ainda não respondeu nesta aba.");
        grafico.FindAll(".mud-charts-gridlines-yaxis path").ShouldBeEmpty();
        grafico.Find(".painel-titulo").TextContent.ShouldBe("Tempo de resposta (ms) · últimos 30 min desta aba");
        grafico.FindAll(".mud-chart-legend-item").ShouldBeEmpty();
        grafico.FindAll(".mud-charts-line-series path").ShouldBeEmpty();
    }

    [Fact]
    public void DeveMostrarSemDados_QuandoAApiNaoTiverRespondidoNestaAba()
    {
        const string SemDados = "Sem dados: a Api ainda não respondeu nesta aba.";
        var (status, semResposta) = Sessao(ApiSemResposta(0), ApiSemResposta(1));
        var (_, comUmaResposta) = Sessao(Respondida(0, Conectada("PostgreSQL", 12)), ApiSemResposta(1));
        JSInterop.Setup<ElementSize>("mudObserveElementSize", _ => true).SetResult(new ElementSize { Width = 700, Height = 300 });

        var grafico = Render<GraficoTempoResposta>(parametros => parametros
            .Add(componente => componente.Historico, semResposta)
            .Add(componente => componente.Janela, status.JanelaDoHistorico));
        var historico = Render<HistoricoVerificacoes>(parametros => parametros
            .Add(componente => componente.Historico, semResposta)
            .Add(componente => componente.Janela, status.JanelaDoHistorico));
        var historicoComResposta = Render<HistoricoVerificacoes>(parametros => parametros
            .Add(componente => componente.Historico, comUmaResposta)
            .Add(componente => componente.Janela, status.JanelaDoHistorico));

        grafico.Find(".painel-titulo").TextContent.ShouldBe("Tempo de resposta (ms) · últimos 30 min desta aba");
        Texto(grafico.Find(".vazio")).ShouldBe(SemDados);
        grafico.FindAll(".mud-chart").ShouldBeEmpty();
        grafico.FindAll("svg").ShouldBeEmpty();
        historico.Find(".painel-titulo").TextContent.ShouldBe("Histórico das verificações · últimos 30 min desta aba");
        Texto(historico.Find(".vazio")).ShouldBe(SemDados);
        historico.FindAll(".historico-linha").ShouldBeEmpty();
        historico.FindAll(".historico-eixo").ShouldBeEmpty();
        // Basta uma resposta guardada para o histórico voltar às células e ao eixo.
        historicoComResposta.FindAll(".vazio").ShouldBeEmpty();
        historicoComResposta.FindAll(".historico-linha .celula").Select(celula => celula.ClassList.Last()).ShouldBe(["celula-ok", "celula-sem"]);
        historicoComResposta.FindAll(".historico-eixo span").Select(Texto).ShouldBe(["agora"]);
    }

    [Fact]
    public void DeveEstenderOAgoraDaPrimeiraColunaAteAMaisRecente_QuandoMontarOEixo()
    {
        var (status, comUma) = Sessao(Respondida(0, Conectada("PostgreSQL", 12)));
        var (_, comTreze) = Sessao(Enumerable.Range(0, 13).Select(indice => Respondida(indice, Conectada("PostgreSQL", 12))).ToArray());

        var marcasComUma = MarcasDoEixo(Render<HistoricoVerificacoes>(parametros => parametros
            .Add(componente => componente.Historico, comUma)
            .Add(componente => componente.Janela, status.JanelaDoHistorico)));
        var marcasComTreze = MarcasDoEixo(Render<HistoricoVerificacoes>(parametros => parametros
            .Add(componente => componente.Historico, comTreze)
            .Add(componente => componente.Janela, status.JanelaDoHistorico)));

        // "agora" termina na célula mais recente e, sem espaço à esquerda, começa na borda do painel, nunca antes dela.
        marcasComUma.ShouldBe([("agora", "grid-column: 1 / 2")]);
        marcasComTreze.ShouldBe([("23:10", "grid-column: 1"), ("agora", "grid-column: 1 / 14")]);
    }

    [Fact]
    public void DeveMostrarUmaCelulaPorVerificacaoComALegenda_QuandoMontarOHistorico()
    {
        var verificacoes = Enumerable.Range(0, 60)
            .Select(indice => indice switch
            {
                23 => Respondida(indice, Conectada("PostgreSQL", 12), Conectada("RabbitMQ", 8), ComErro("Keycloak", 5000)),
                >= 56 => ApiSemResposta(indice),
                _ => Respondida(indice, Conectada("PostgreSQL", 12), Conectada("RabbitMQ", 8), Conectada("Keycloak", 41)),
            })
            .ToArray();
        var (status, historico) = Sessao(verificacoes);

        var painel = Render<HistoricoVerificacoes>(parametros => parametros
            .Add(componente => componente.Historico, historico)
            .Add(componente => componente.Janela, status.JanelaDoHistorico));

        painel.Find(".painel-titulo").TextContent.ShouldBe("Histórico das verificações · últimos 30 min desta aba");
        painel.FindAll(".historico-nome").Select(Texto).ShouldBe(["PostgreSQL", "RabbitMQ", "Keycloak"]);
        var keycloak = painel.FindAll(".historico-linha")[2].QuerySelectorAll(".celula").Select(celula => celula.ClassList.Last()).ToList();
        keycloak.Count.ShouldBe(60);
        keycloak[23].ShouldBe("celula-erro");
        keycloak.Take(23).ShouldAllBe(classe => classe == "celula-ok");
        keycloak.Skip(56).ShouldAllBe(classe => classe == "celula-sem");
        painel.FindAll(".historico-eixo span").Select(marca => (Texto(marca), marca.GetAttribute("style")))
            .ShouldBe([("23:10", "grid-column: 1"), ("23:20", "grid-column: 21"), ("23:30", "grid-column: 41"), ("agora", "grid-column: 1 / 61")]);
        painel.FindAll(".historico-legenda > span").Select(Texto).ShouldBe(["Conectado", "Erro", "Api sem resposta"]);
        painel.FindAll(".historico-legenda > span > .celula").Select(celula => celula.ClassList.Last())
            .ShouldBe(["celula-ok", "celula-erro", "celula-sem"]);
    }

    private static List<(string Texto, string? Estilo)> MarcasDoEixo(IRenderedComponent<HistoricoVerificacoes> painel) =>
        painel.FindAll(".historico-eixo span").Select(marca => (Texto(marca), marca.GetAttribute("style"))).ToList();

    private static List<string> Campos(IElement resumo) =>
        resumo.QuerySelectorAll(".campos > div")
            .Select(campo => Texto(campo.QuerySelector("dt")!) + ": " + Texto(campo.QuerySelector("dd")!))
            .ToList();

    private static string Texto(IElement elemento) =>
        string.Join(' ', elemento.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // O painel mostra a última verificação; o histórico guarda todas.
    private static (PainelStatus Painel, HistoricoSessao Historico) Sessao(params ResultadoConsulta[] verificacoes)
    {
        var historico = new HistoricoSessao();
        foreach (var verificacao in verificacoes)
            historico.Registrar(verificacao);

        return (new PainelStatus(verificacoes[^1], Intervalo), historico);
    }

    private static ResultadoConsulta Respondida(int indice, params DependenciaDto[] dependencias) =>
        new(SituacaoConsulta.Ok,
            new StatusDto("IntegrationHub", "Production", "1.0.0+0de3ba1", new DateTimeOffset(2026, 12, 9, 21, 14, 3, TimeSpan.Zero),
                dependencias, ["Salesforce"]),
            Inicio.AddSeconds(30 * indice));

    private static ResultadoConsulta ApiSemResposta(int indice) =>
        new(SituacaoConsulta.ApiIndisponivel, null, Inicio.AddSeconds(30 * indice));

    private static DependenciaDto Conectada(string nome, long tempoEmMs) => new(nome, "Conectado", tempoEmMs);

    private static DependenciaDto ComErro(string nome, long tempoEmMs) => new(nome, "Erro", tempoEmMs);
}
