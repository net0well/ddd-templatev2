using Npgsql;

namespace IntegrationHub.IntegrationTests.Persistence.Migrations;

public sealed class CriarTabelaRegistrosAuditoriaTests(Infraestrutura infraestrutura)
{
    [Fact]
    public async Task DeveCriarATabelaComAsColunasEOsIndices_QuandoAplicarAMigrationNumBancoNovo()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var banco = await infraestrutura.CriarBancoComMigrationsAsync(cancellationToken);
        await using var conexao = new NpgsqlConnection(banco);
        await conexao.OpenAsync(cancellationToken);

        var colunas = await LerAsync(conexao, """
            SELECT column_name || ' ' || udt_name || coalesce('(' || character_maximum_length || ')', '') || ' ' || is_nullable
            FROM information_schema.columns
            WHERE table_schema = 'integrationhub' AND table_name = 'registros_auditoria'
            ORDER BY ordinal_position
            """, cancellationToken);
        var indices = await LerAsync(conexao, """
            SELECT indexdef FROM pg_indexes
            WHERE schemaname = 'integrationhub' AND tablename = 'registros_auditoria'
            ORDER BY indexname
            """, cancellationToken);
        var migrations = await LerAsync(conexao, "SELECT migration_id FROM integrationhub.__ef_migrations_history", cancellationToken);

        colunas.ShouldBe(
        [
            "id uuid NO",
            "quando timestamptz NO",
            "acao varchar(40) NO",
            "objeto varchar(40) NO",
            "autor_id varchar(64) YES",
            "autor_nome varchar(511) NO",
            "alvo_id varchar(64) YES",
            "alvo_nome varchar(511) YES",
            "alvo_email varchar(255) YES",
            "resultado varchar(20) NO",
            "campos_alterados _text NO",
            "perfil varchar(20) YES",
            "trace_id varchar(32) YES",
        ]);
        indices.ShouldBe(
        [
            "CREATE INDEX ix_registros_auditoria_acao_quando ON integrationhub.registros_auditoria USING btree (acao, quando)",
            "CREATE INDEX ix_registros_auditoria_quando ON integrationhub.registros_auditoria USING btree (quando)",
            "CREATE UNIQUE INDEX pk_registros_auditoria ON integrationhub.registros_auditoria USING btree (id)",
        ]);
        migrations.ShouldBe(["20261211123418_CriarTabelaRegistrosAuditoria", "20261211203830_AlargarNomesRegistrosAuditoria"]);
    }

    private static async Task<List<string>> LerAsync(NpgsqlConnection conexao, string sql, CancellationToken cancellationToken)
    {
        await using var comando = new NpgsqlCommand(sql, conexao);
        await using var leitor = await comando.ExecuteReaderAsync(cancellationToken);
        var linhas = new List<string>();
        while (await leitor.ReadAsync(cancellationToken))
            linhas.Add(leitor.GetString(0));

        return linhas;
    }
}
