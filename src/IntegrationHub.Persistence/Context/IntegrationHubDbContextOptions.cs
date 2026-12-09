using IntegrationHub.Persistence.Helpers;
using Microsoft.EntityFrameworkCore;

namespace IntegrationHub.Persistence.Context;

// Usado pela Api e pela factory do dotnet ef, para a migration sair com as mesmas opções do runtime.
public static class IntegrationHubDbContextOptions
{
    public const string NomeDaConnectionString = "integrationhub-db";

    public static void Configurar(DbContextOptionsBuilder builder, string? connectionString) =>
        builder
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(
                SchemaHelper.TabelaHistoricoMigrations, SchemaHelper.SchemaAplicacao))
            .UseSnakeCaseNamingConvention();
}
