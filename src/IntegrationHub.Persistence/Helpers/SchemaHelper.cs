namespace IntegrationHub.Persistence.Helpers;

public static class SchemaHelper
{
    public const string SchemaAplicacao = "integrationhub";
    public const string SchemaWolverine = "wolverine";
    public const string SchemaHangfire = "hangfire";
    public const string TabelaHistoricoMigrations = "__ef_migrations_history";

    public const string Contas = "contas";
    public const string Contatos = "contatos";
    public const string Oportunidades = "oportunidades";
    public const string ExecucoesSincronizacao = "execucoes_sincronizacao";
    public const string AtualizacoesEmLote = "atualizacoes_em_lote";
    public const string AtualizacoesEmLoteFalhas = "atualizacoes_em_lote_falhas";
    public const string Exportacoes = "exportacoes";
    public const string RegistrosAuditoria = "registros_auditoria";
}
