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
            SchemaHelper.TabelaHistoricoMigrations, SchemaHelper.RegistrosAuditoria
        ];

        var constantes = typeof(SchemaHelper).GetFields().Length;

        nomes.ShouldBe(
        [
            "integrationhub", "wolverine", "hangfire", "__ef_migrations_history", "registros_auditoria"
        ]);
        constantes.ShouldBe(nomes.Length);
    }
}
