using IntegrationHub.Persistence.Helpers;
using Microsoft.EntityFrameworkCore;

namespace IntegrationHub.Persistence.Context;

public sealed class IntegrationHubDbContext(DbContextOptions<IntegrationHubDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(SchemaHelper.SchemaAplicacao);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IntegrationHubDbContext).Assembly);
    }
}
