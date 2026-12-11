using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace IntegrationHub.IntegrationTests.Api.Exemplos;

// Põe a LinhaExemplo no modelo do IntegrationHubDbContext só no host de teste que pedir, sem mudar o src.
public sealed class ModeloExemploCustomizer(ModelCustomizerDependencies dependencias) : RelationalModelCustomizer(dependencias)
{
    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        base.Customize(modelBuilder, context);
        modelBuilder.Entity<LinhaExemplo>();
    }
}
