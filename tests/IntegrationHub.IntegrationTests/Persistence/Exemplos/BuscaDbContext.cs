using Microsoft.EntityFrameworkCore;

namespace IntegrationHub.IntegrationTests.Persistence.Exemplos;

public sealed class BuscaDbContext(DbContextOptions<BuscaDbContext> options) : DbContext(options)
{
    public DbSet<TextoDeBusca> Textos => Set<TextoDeBusca>();
}
