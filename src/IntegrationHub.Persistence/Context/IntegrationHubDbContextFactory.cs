using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace IntegrationHub.Persistence.Context;

public sealed class IntegrationHubDbContextFactory : IDesignTimeDbContextFactory<IntegrationHubDbContext>
{
    // Sem senha: para aplicar no banco, o dotnet ef recebe a connection string completa no --connection.
    private const string BancoLocal = "Host=localhost;Port=5432;Database=integrationhub;Username=postgres";

    public IntegrationHubDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(
            $"ConnectionStrings__{IntegrationHubDbContextOptions.NomeDaConnectionString}") ?? BancoLocal;
        var builder = new DbContextOptionsBuilder<IntegrationHubDbContext>();
        IntegrationHubDbContextOptions.Configurar(builder, connectionString);

        return new IntegrationHubDbContext(builder.Options);
    }
}
