namespace IntegrationHub.IntegrationTests.Persistence.Exemplos;

public sealed record OpcoesContexto(
    string? SchemaPadrao,
    string? TabelaDeHistorico,
    string? SchemaDoHistorico,
    string? TabelaDeExemplo,
    string ColunaDeExemplo);
