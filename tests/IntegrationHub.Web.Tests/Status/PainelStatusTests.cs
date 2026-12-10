using System.Globalization;
using Bunit;
using IntegrationHub.Web.Components.Status;
using IntegrationHub.Web.Status;
using MudBlazor.Services;

namespace IntegrationHub.Web.Tests.Status;

public sealed class PainelStatusTests
{
    private static readonly DateTimeOffset VerificadoEm = new(2026, 12, 9, 23, 40, 12, TimeSpan.Zero);
    private static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(30);

    [Fact]
    public void DeveListarOsConectoresOuNenhum_QuandoMontarOPainel()
    {
        var um = Painel(Status() with { Conectores = ["Salesforce"] });
        var dois = Painel(Status() with { Conectores = ["Salesforce", "Totvs"] });
        var nenhum = Painel(Status() with { Conectores = [] });

        um.Conectores.ShouldBe("Salesforce");
        dois.Conectores.ShouldBe("Salesforce, Totvs");
        nenhum.Conectores.ShouldBe("Nenhum");
    }

    [Fact]
    public void DeveListarAsDependenciasNaOrdemComSituacaoETempo_QuandoMontarOPainel()
    {
        var painel = Painel(Status(Conectada("PostgreSQL", 12), ComErro("RabbitMQ", 3002), Conectada("Keycloak", 41)));

        painel.Dependencias.ShouldBe(
        [
            new LinhaDependencia("PostgreSQL", "Conectado", "12 ms", Conectada: true),
            new LinhaDependencia("RabbitMQ", "Erro", "3002 ms", Conectada: false),
            new LinhaDependencia("Keycloak", "Conectado", "41 ms", Conectada: true),
        ]);
    }

    [Fact]
    public void DeveFormatarAHoraDaVerificacaoEmUtc_QuandoMontarOPainel()
    {
        var culturaDoTeste = CultureInfo.CurrentCulture;
        // Cultura com outros separadores: o formato não pode depender da cultura do servidor.
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            var deBrasilia = new PainelStatus(
                new ResultadoConsulta(SituacaoConsulta.Ok, Status(), new DateTimeOffset(2026, 12, 9, 20, 40, 12, TimeSpan.FromHours(-3))), Intervalo);
            var semResposta = new PainelStatus(
                new ResultadoConsulta(SituacaoConsulta.ApiIndisponivel, null, new DateTimeOffset(2026, 1, 5, 8, 3, 9, TimeSpan.Zero)), Intervalo);

            deBrasilia.VerificadoEm.ShouldBe("09/12/2026 23:40:12 UTC");
            semResposta.VerificadoEm.ShouldBe("05/01/2026 08:03:09 UTC");
        }
        finally
        {
            CultureInfo.CurrentCulture = culturaDoTeste;
        }
    }

    [Fact]
    public void DeveFormatarADataDaVersaoEmUtc_QuandoMontarOPainel()
    {
        var deBrasilia = Painel(Status() with { DataDaVersao = new DateTimeOffset(2026, 12, 9, 18, 14, 3, TimeSpan.FromHours(-3)) });
        var deOutroDia = Painel(Status() with { DataDaVersao = new DateTimeOffset(2026, 3, 1, 1, 2, 3, TimeSpan.FromHours(2)) });

        deBrasilia.DataDaVersao.ShouldBe("09/12/2026 21:14:03 UTC");
        deOutroDia.DataDaVersao.ShouldBe("28/02/2026 23:02:03 UTC");
    }

    [Fact]
    public void DeveMostrarNaoInformada_QuandoFaltarVersaoOuData()
    {
        var versaoVazia = Painel(Status() with { Versao = "" });
        var versaoEmBranco = Painel(Status() with { Versao = "   " });
        var semData = Painel(Status() with { DataDaVersao = null });
        var completo = Painel(Status());

        versaoVazia.Versao.ShouldBe("não informada");
        versaoEmBranco.Versao.ShouldBe("não informada");
        semData.DataDaVersao.ShouldBe("não informada");
        semData.Versao.ShouldBe("1.0.0+0de3ba1");
        completo.Versao.ShouldBe("1.0.0+0de3ba1");
        completo.DataDaVersao.ShouldBe("09/12/2026 21:14:03 UTC");
    }

    [Fact]
    public void DeveAbreviarOCommit_QuandoAVersaoTrouxerOCommitCompleto()
    {
        const string completa = "1.0.0+5a613dc786a38e00d86c4b11df0cfbc5c673c148";

        var comCommitCompleto = Painel(Status() with { Versao = completa });
        var comCommitCurto = Painel(Status() with { Versao = "1.0.0+0de3ba1" });
        var semCommit = Painel(Status() with { Versao = "1.0.0" });
        var semStatus = Painel(null);

        comCommitCompleto.Versao.ShouldBe("1.0.0+5a613dc");
        comCommitCompleto.VersaoCompleta.ShouldBe(completa);
        comCommitCurto.Versao.ShouldBe("1.0.0+0de3ba1");
        semCommit.Versao.ShouldBe("1.0.0");
        semStatus.VersaoCompleta.ShouldBeNull();
    }

    [Fact]
    public void DeveCalcularASituacaoGeral_QuandoMontarOPainel()
    {
        var operacional = Painel(Status(Conectada("PostgreSQL", 12), Conectada("RabbitMQ", 8), Conectada("Keycloak", 41)));
        var degradado = Painel(Status(Conectada("PostgreSQL", 12), ComErro("RabbitMQ", 3002), Conectada("Keycloak", 41)));
        var todasComErro = Painel(Status(ComErro("PostgreSQL", 5000), ComErro("RabbitMQ", 3002)));
        var indisponivel = Painel(null);

        (operacional.SituacaoGeral, operacional.TextoDaSituacaoGeral).ShouldBe((SituacaoGeral.Operacional, "Operacional"));
        (degradado.SituacaoGeral, degradado.TextoDaSituacaoGeral).ShouldBe((SituacaoGeral.Degradado, "Degradado"));
        (todasComErro.SituacaoGeral, todasComErro.TextoDaSituacaoGeral).ShouldBe((SituacaoGeral.Degradado, "Degradado"));
        (indisponivel.SituacaoGeral, indisponivel.TextoDaSituacaoGeral).ShouldBe((SituacaoGeral.Indisponivel, "Indisponível"));
    }

    [Fact]
    public void DeveMostrarDependenciasConectadasEAmbiente_QuandoMontarOPainel()
    {
        var comUmErro = Painel(Status(Conectada("PostgreSQL", 12), ComErro("RabbitMQ", 3002), Conectada("Keycloak", 41)));
        var todasConectadas = Painel(Status(Conectada("PostgreSQL", 12), Conectada("RabbitMQ", 8), Conectada("Keycloak", 41)));

        comUmErro.DependenciasConectadas.ShouldBe("2 de 3 conectadas");
        todasConectadas.DependenciasConectadas.ShouldBe("3 de 3 conectadas");
        comUmErro.Ambiente.ShouldBe("Produção (Production)");
        Painel(Status() with { Ambiente = "Development" }).Ambiente.ShouldBe("Desenvolvimento (Development)");
        Painel(Status() with { Ambiente = "QA" }).Ambiente.ShouldBe("QA");
    }

    [Fact]
    public void DeveMontarOAvisoNoSingularENoPlural_QuandoHouverDependenciasComErro()
    {
        var umaComErro = Painel(Status(Conectada("PostgreSQL", 12), ComErro("RabbitMQ", 3002), Conectada("Keycloak", 41)));
        var duasComErro = Painel(Status(Conectada("PostgreSQL", 12), ComErro("RabbitMQ", 3002), ComErro("Keycloak", 5000)));
        var semErro = Painel(Status(Conectada("PostgreSQL", 12), Conectada("RabbitMQ", 8), Conectada("Keycloak", 41)));

        umaComErro.Aviso.ShouldBe("1 dependência com erro: RabbitMQ.");
        duasComErro.Aviso.ShouldBe("2 dependências com erro: RabbitMQ, Keycloak.");
        semErro.Aviso.ShouldBeNull();
    }

    [Fact]
    public void DeveAvisarANovaTentativaComOIntervalo_QuandoAApiNaoResponder()
    {
        Painel(null, TimeSpan.FromSeconds(30)).Aviso.ShouldBe("Não foi possível consultar a Api. Nova tentativa em 30 s.");
        Painel(null, TimeSpan.FromSeconds(5)).Aviso.ShouldBe("Não foi possível consultar a Api. Nova tentativa em 5 s.");
        Painel(null, TimeSpan.FromMinutes(2)).Aviso.ShouldBe("Não foi possível consultar a Api. Nova tentativa em 2 min.");
        Painel(null, TimeSpan.FromSeconds(90)).Aviso.ShouldBe("Não foi possível consultar a Api. Nova tentativa em 1 min 30 s.");
        Painel(null, TimeSpan.FromMinutes(10)).Aviso.ShouldBe("Não foi possível consultar a Api. Nova tentativa em 10 min.");
        Painel(Status(), TimeSpan.FromSeconds(90)).IntervaloDeAtualizacao.ShouldBe("1 min 30 s");
    }

    [Fact]
    public void DeveDizerAJanelaDoHistorico_QuandoOIntervaloMudar()
    {
        using var tela = new BunitContext();
        tela.JSInterop.Mode = JSRuntimeMode.Loose;
        tela.Services.AddMudServices();
        var historico = new HistoricoSessao();
        historico.Registrar(new ResultadoConsulta(SituacaoConsulta.Ok, Status(Conectada("PostgreSQL", 12)), VerificadoEm));
        var aCada5Segundos = Painel(Status(), TimeSpan.FromSeconds(5));
        var aCada10Minutos = Painel(null, TimeSpan.FromMinutes(10));

        var grafico = tela.Render<GraficoTempoResposta>(parametros => parametros
            .Add(componente => componente.Historico, historico)
            .Add(componente => componente.Janela, aCada5Segundos.JanelaDoHistorico));
        var verificacoes = tela.Render<HistoricoVerificacoes>(parametros => parametros
            .Add(componente => componente.Historico, historico)
            .Add(componente => componente.Janela, aCada10Minutos.JanelaDoHistorico));

        // 60 verificações guardadas vezes o intervalo; com 30 s, o texto de sempre.
        Painel(Status(), TimeSpan.FromSeconds(30)).JanelaDoHistorico.ShouldBe("últimos 30 min");
        aCada5Segundos.JanelaDoHistorico.ShouldBe("últimos 5 min");
        Painel(Status(), TimeSpan.FromMinutes(1)).JanelaDoHistorico.ShouldBe("últimas 1 h");
        Painel(Status(), TimeSpan.FromSeconds(90)).JanelaDoHistorico.ShouldBe("últimas 1 h 30 min");
        aCada10Minutos.JanelaDoHistorico.ShouldBe("últimas 10 h");
        grafico.Find(".painel-titulo").TextContent.ShouldBe("Tempo de resposta (ms) · últimos 5 min desta aba");
        verificacoes.Find(".painel-titulo").TextContent.ShouldBe("Histórico das verificações · últimas 10 h desta aba");
    }

    [Fact]
    public void DeveMostrarTracoNosCamposDaApi_QuandoAApiNaoResponder()
    {
        var painel = Painel(null);

        painel.Aplicacao.ShouldBe("—");
        painel.Ambiente.ShouldBe("—");
        painel.Versao.ShouldBe("—");
        painel.DataDaVersao.ShouldBe("—");
        painel.Conectores.ShouldBe("—");
        painel.DependenciasConectadas.ShouldBe("—");
        painel.Dependencias.ShouldBeEmpty();
        painel.VerificadoEm.ShouldBe("09/12/2026 23:40:12 UTC");
    }

    private static PainelStatus Painel(StatusDto? status, TimeSpan? intervalo = null) =>
        new(new ResultadoConsulta(status is null ? SituacaoConsulta.ApiIndisponivel : SituacaoConsulta.Ok, status, VerificadoEm),
            intervalo ?? Intervalo);

    private static StatusDto Status(params DependenciaDto[] dependencias) =>
        new("IntegrationHub", "Production", "1.0.0+0de3ba1", new DateTimeOffset(2026, 12, 9, 21, 14, 3, TimeSpan.Zero), dependencias, ["Salesforce"]);

    private static DependenciaDto Conectada(string nome, long tempoEmMs) => new(nome, "Conectado", tempoEmMs);

    private static DependenciaDto ComErro(string nome, long tempoEmMs) => new(nome, "Erro", tempoEmMs);
}
