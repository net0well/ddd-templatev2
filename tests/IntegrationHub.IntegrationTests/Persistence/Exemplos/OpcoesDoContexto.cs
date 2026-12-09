namespace IntegrationHub.IntegrationTests.Persistence.Exemplos;

public sealed record OpcoesDoContexto(
    string? SchemaPadrao,
    string? TabelaDeHistorico,
    string? SchemaDoHistorico,
    string? TabelaDeExemplo,
    string ColunaDeExemplo);
