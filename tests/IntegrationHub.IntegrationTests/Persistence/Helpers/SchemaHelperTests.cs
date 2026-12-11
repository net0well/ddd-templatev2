using IntegrationHub.Persistence.Helpers;

namespace IntegrationHub.IntegrationTests.Persistence.Helpers;

public sealed class SchemaHelperTests
{
    [Fact]
    public void DeveTerOsNomesDosDocs_QuandoLerAsConstantes()
    {
        string[] nomes =
        [
            SchemaHelper.SchemaAplicacao, SchemaHelper.SchemaWolverine, SchemaHelper.SchemaHangfire,
            SchemaHelper.TabelaHistoricoMigrations, SchemaHelper.Contas, SchemaHelper.Contatos, SchemaHelper.Oportunidades,
            SchemaHelper.ExecucoesSincronizacao, SchemaHelper.AtualizacoesEmLote, SchemaHelper.AtualizacoesEmLoteFalhas,
            SchemaHelper.Exportacoes, SchemaHelper.RegistrosAuditoria
        ];

        var constantes = typeof(SchemaHelper).GetFields().Length;

        nomes.ShouldBe(
        [
            "integrationhub", "wolverine", "hangfire", "__ef_migrations_history", "contas", "contatos", "oportunidades",
            "execucoes_sincronizacao", "atualizacoes_em_lote", "atualizacoes_em_lote_falhas", "exportacoes", "registros_auditoria"
        ]);
        constantes.ShouldBe(nomes.Length);
    }
}
