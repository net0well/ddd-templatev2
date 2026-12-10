using IntegrationHub.Web.Status;

namespace IntegrationHub.Web.Tests.Status;

// Uma verificação a cada 30 s a partir de 23:10:30 UTC, com o horário de Brasília na hora da consulta (as horas do
// histórico saem em UTC).
public sealed class HistoricoDaSessaoTests
{
    private static readonly DateTimeOffset Inicio = new(2026, 12, 9, 20, 10, 30, TimeSpan.FromHours(-3));

    [Fact]
    public void DeveGuardarAsUltimas60Verificacoes_QuandoRegistrar()
    {
        var historico = new HistoricoDaSessao();
        historico.Registrar(Respondida(0, Conectada("PostgreSQL", 12), ComErro("RabbitMQ", 3002)));
        for (var indice = 1; indice < 60; indice++)
            historico.Registrar(Respondida(indice, Conectada("PostgreSQL", 12), Conectada("RabbitMQ", 8)));
        historico.Registrar(new ResultadoDaConsulta(SituacaoDaConsulta.SessaoEncerrada, null, Inicio.AddMinutes(30)));

        var quantidadeCom60 = historico.Quantidade;
        var celulasCom60 = historico.Celulas("RabbitMQ");
        var desdeCom60 = historico.VerificacoesNaSessao;
        var disponibilidadeCom60 = historico.DisponibilidadeGeral;
        historico.Registrar(Respondida(60, Conectada("PostgreSQL", 12), Conectada("RabbitMQ", 8)));

        // A sessão encerrada não entrou: a primeira verificação, com o erro, continuava guardada.
        quantidadeCom60.ShouldBe(60);
        celulasCom60.Count.ShouldBe(60);
        celulasCom60[0].ShouldBe(SituacaoDaCelula.Erro);
        desdeCom60.ShouldBe("60 (desde 23:10:30 UTC)");
        disponibilidadeCom60.ShouldBe("98,3% (59 de 60 verificações)");
        historico.Quantidade.ShouldBe(60);
        historico.Celulas("RabbitMQ").Count.ShouldBe(60);
        historico.Celulas("RabbitMQ").ShouldAllBe(celula => celula == SituacaoDaCelula.Conectado);
        historico.VerificacoesNaSessao.ShouldBe("60 (desde 23:11:00 UTC)");
        historico.DisponibilidadeGeral.ShouldBe("100% (60 de 60 verificações)");
        historico.RotulosDasSeries.Count.ShouldBe(60);
        historico.RotulosDasSeries[0].ShouldBe("23:11");
        historico.RotulosDasSeries[^1].ShouldBe("23:40");
    }

    [Fact]
    public void DeveMontarUmaSeriePorDependenciaComAHora_QuandoMontarAsSeries()
    {
        var historico = new HistoricoDaSessao();
        historico.Registrar(Respondida(0, Conectada("PostgreSQL", 10), Conectada("RabbitMQ", 6), Conectada("Keycloak", 32)));
        historico.Registrar(ApiSemResposta(1));
        historico.Registrar(Respondida(2, Conectada("PostgreSQL", 12), ComErro("RabbitMQ", 3001), Conectada("Keycloak", 40)));
        historico.Registrar(Respondida(3, Conectada("PostgreSQL", 11), Conectada("RabbitMQ", 7), Conectada("Keycloak", 35), Conectada("Redis", 3)));

        historico.RotulosDasSeries.ShouldBe(["23:10", "23:11", "23:12"]);
        historico.Dependencias.ShouldBe(["PostgreSQL", "RabbitMQ", "Keycloak", "Redis"]);
        historico.Series.Select(serie => serie.Dependencia).ShouldBe(["PostgreSQL", "RabbitMQ", "Keycloak", "Redis"]);
        historico.Series[0].TemposEmMs.ShouldBe([10L, 12L, 11L]);
        historico.Series[1].TemposEmMs.ShouldBe([6L, 3001L, 7L]);
        historico.Series[2].TemposEmMs.ShouldBe([32L, 40L, 35L]);
        historico.Series[3].TemposEmMs.ShouldBe([null, null, 3L]);
    }

    [Fact]
    public void DeveMarcarAsCelulasPorSituacao_QuandoMontarOHistorico()
    {
        var historico = new HistoricoDaSessao();
        historico.Registrar(Respondida(0, Conectada("PostgreSQL", 10), Conectada("RabbitMQ", 6)));
        historico.Registrar(Respondida(1, Conectada("PostgreSQL", 12), ComErro("RabbitMQ", 3001)));
        historico.Registrar(ApiSemResposta(2));
        historico.Registrar(Respondida(3, Conectada("PostgreSQL", 11), Conectada("RabbitMQ", 7), ComErro("Redis", 2000)));

        historico.Celulas("PostgreSQL").ShouldBe(
            [SituacaoDaCelula.Conectado, SituacaoDaCelula.Conectado, SituacaoDaCelula.SemResposta, SituacaoDaCelula.Conectado]);
        historico.Celulas("RabbitMQ").ShouldBe(
            [SituacaoDaCelula.Conectado, SituacaoDaCelula.Erro, SituacaoDaCelula.SemResposta, SituacaoDaCelula.Conectado]);
        historico.Celulas("Redis").ShouldBe(
            [SituacaoDaCelula.SemResposta, SituacaoDaCelula.SemResposta, SituacaoDaCelula.SemResposta, SituacaoDaCelula.Erro]);
    }

    [Fact]
    public void DeveCalcularADisponibilidadeDeCadaDependencia_QuandoHouverVerificacoes()
    {
        var sessaoCheia = new HistoricoDaSessao();
        for (var indice = 0; indice < 60; indice++)
        {
            sessaoCheia.Registrar(Respondida(indice,
                Conectada("PostgreSQL", 12),
                indice is 10 or 20 ? ComErro("RabbitMQ", 3002) : Conectada("RabbitMQ", 8),
                indice % 2 == 0 ? ComErro("Keycloak", 5000) : Conectada("Keycloak", 41)));
        }
        var comApiSemResposta = new HistoricoDaSessao();
        comApiSemResposta.Registrar(Respondida(0, Conectada("PostgreSQL", 10), Conectada("RabbitMQ", 6)));
        comApiSemResposta.Registrar(Respondida(1, Conectada("PostgreSQL", 12), ComErro("RabbitMQ", 3001)));
        comApiSemResposta.Registrar(ApiSemResposta(2));
        comApiSemResposta.Registrar(Respondida(3, Conectada("PostgreSQL", 11), Conectada("RabbitMQ", 7), Conectada("Redis", 3)));

        sessaoCheia.DisponibilidadeDe("PostgreSQL").ShouldBe("100%");
        sessaoCheia.DisponibilidadeDe("RabbitMQ").ShouldBe("96,7%");
        sessaoCheia.DisponibilidadeDe("Keycloak").ShouldBe("50%");
        comApiSemResposta.DisponibilidadeDe("PostgreSQL").ShouldBe("100%");
        comApiSemResposta.DisponibilidadeDe("RabbitMQ").ShouldBe("66,7%");
        comApiSemResposta.DisponibilidadeDe("Redis").ShouldBe("100%");
        comApiSemResposta.DisponibilidadeDe("Outra").ShouldBeNull();
    }

    [Fact]
    public void DeveCalcularADisponibilidadeGeral_QuandoHouverVerificacoes()
    {
        var sessaoCheia = new HistoricoDaSessao();
        for (var indice = 0; indice < 60; indice++)
        {
            sessaoCheia.Registrar(indice switch
            {
                15 => Respondida(indice, Conectada("PostgreSQL", 12), ComErro("RabbitMQ", 3002)),
                40 => ApiSemResposta(indice),
                _ => Respondida(indice, Conectada("PostgreSQL", 12), Conectada("RabbitMQ", 8)),
            });
        }
        var umaConectada = new HistoricoDaSessao();
        umaConectada.Registrar(Respondida(0, Conectada("PostgreSQL", 12)));
        var umaSemResposta = new HistoricoDaSessao();
        umaSemResposta.Registrar(ApiSemResposta(0));
        var duas = new HistoricoDaSessao();
        duas.Registrar(Respondida(0, Conectada("PostgreSQL", 12)));
        duas.Registrar(Respondida(1, ComErro("PostgreSQL", 5000)));

        sessaoCheia.DisponibilidadeGeral.ShouldBe("96,7% (58 de 60 verificações)");
        umaConectada.DisponibilidadeGeral.ShouldBe("100% (1 de 1 verificação)");
        umaSemResposta.DisponibilidadeGeral.ShouldBe("0% (0 de 1 verificação)");
        duas.DisponibilidadeGeral.ShouldBe("50% (1 de 2 verificações)");
    }

    [Fact]
    public void DeveCalcularOTempoMedioEAPrimeiraVerificacao_QuandoHouverVerificacoes()
    {
        var historico = new HistoricoDaSessao();
        historico.Registrar(ApiSemResposta(0));
        historico.Registrar(Respondida(1, Conectada("PostgreSQL", 10), Conectada("RabbitMQ", 6), Conectada("Keycloak", 32)));
        historico.Registrar(Respondida(2, Conectada("PostgreSQL", 12), ComErro("RabbitMQ", 3001), Conectada("Keycloak", 40)));
        var meioMilissegundo = new HistoricoDaSessao();
        meioMilissegundo.Registrar(Respondida(0, Conectada("PostgreSQL", 10), Conectada("RabbitMQ", 11)));
        var soSemResposta = new HistoricoDaSessao();
        soSemResposta.Registrar(ApiSemResposta(0));

        // (10 + 6 + 32 + 12 + 3001 + 40) / 6 = 516,8; a verificação sem resposta não entra.
        historico.TempoMedio.ShouldBe("517 ms");
        historico.VerificacoesNaSessao.ShouldBe("3 (desde 23:10:30 UTC)");
        meioMilissegundo.TempoMedio.ShouldBe("11 ms");
        soSemResposta.TempoMedio.ShouldBeNull();
        soSemResposta.VerificacoesNaSessao.ShouldBe("1 (desde 23:10:30 UTC)");
    }

    [Fact]
    public void DeveMarcarAsHorasEAgoraNoEixo_QuandoMontarOHistorico()
    {
        var cheio = new HistoricoDaSessao();
        for (var indice = 0; indice < 60; indice++)
            cheio.Registrar(indice % 2 == 0 ? Respondida(indice, Conectada("PostgreSQL", 12)) : ApiSemResposta(indice));
        var comTreze = new HistoricoDaSessao();
        for (var indice = 0; indice < 13; indice++)
            comTreze.Registrar(Respondida(indice, Conectada("PostgreSQL", 12)));
        var comDoze = new HistoricoDaSessao();
        for (var indice = 0; indice < 12; indice++)
            comDoze.Registrar(Respondida(indice, Conectada("PostgreSQL", 12)));
        var comUma = new HistoricoDaSessao();
        comUma.Registrar(ApiSemResposta(0));

        // Horas de todas as verificações guardadas, com ou sem resposta da Api, como as células.
        cheio.MarcasDoEixo.ShouldBe([new(0, "23:10"), new(20, "23:20"), new(40, "23:30"), new(59, "agora")]);
        comTreze.MarcasDoEixo.ShouldBe([new(0, "23:10"), new(12, "agora")]);
        comDoze.MarcasDoEixo.ShouldBe([new(11, "agora")]);
        comUma.MarcasDoEixo.ShouldBe([new(0, "agora")]);
        new HistoricoDaSessao().MarcasDoEixo.ShouldBeEmpty();
    }

    [Fact]
    public void DeveFicarSemValores_QuandoNaoHouverVerificacoes()
    {
        var historico = new HistoricoDaSessao();
        historico.Registrar(new ResultadoDaConsulta(SituacaoDaConsulta.SessaoEncerrada, null, Inicio));

        historico.Quantidade.ShouldBe(0);
        historico.Dependencias.ShouldBeEmpty();
        historico.RotulosDasSeries.ShouldBeEmpty();
        historico.Series.ShouldBeEmpty();
        historico.Celulas("PostgreSQL").ShouldBeEmpty();
        historico.DisponibilidadeDe("PostgreSQL").ShouldBeNull();
        historico.DisponibilidadeGeral.ShouldBeNull();
        historico.TempoMedio.ShouldBeNull();
        historico.VerificacoesNaSessao.ShouldBeNull();
    }

    private static ResultadoDaConsulta Respondida(int indice, params DependenciaDaApi[] dependencias) =>
        new(SituacaoDaConsulta.Ok,
            new StatusDaApi("IntegrationHub", "Production", "1.0.0+0de3ba1", null, dependencias, ["Salesforce"]),
            Inicio.AddSeconds(30 * indice));

    private static ResultadoDaConsulta ApiSemResposta(int indice) =>
        new(SituacaoDaConsulta.ApiIndisponivel, null, Inicio.AddSeconds(30 * indice));

    private static DependenciaDaApi Conectada(string nome, long tempoEmMs) => new(nome, "Conectado", tempoEmMs);

    private static DependenciaDaApi ComErro(string nome, long tempoEmMs) => new(nome, "Erro", tempoEmMs);
}
