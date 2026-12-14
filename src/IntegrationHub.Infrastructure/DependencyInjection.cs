using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Persistence.Context;
using IntegrationHub.Persistence.Helpers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.FluentValidation;
using Wolverine.Postgresql;

namespace IntegrationHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services) =>
        services.AddInjectableServices(typeof(DependencyInjection).Assembly);

    // Configuração do Wolverine igual na Api e no Jobs. O handler que depende do DbContext roda numa transação que o
    // Wolverine abre e confirma (com o SaveChanges); o armazenamento das mensagens fica no schema wolverine do banco.
    public static void ConfigurarWolverineComum(this WolverineOptions opts, IConfiguration configuracao, IHostEnvironment ambiente)
    {
        var banco = configuracao.GetConnectionString(IntegrationHubDbContextOptions.NomeDaConnectionString)!;

        opts.PersistMessagesWithPostgresql(banco, SchemaHelper.SchemaWolverine);
        opts.UseEntityFrameworkCoreTransactions();
        opts.Policies.AutoApplyTransactions();
        opts.UseFluentValidation();
        opts.Discovery.IncludeAssembly(typeof(Application.DependencyInjection).Assembly);

        if (ambiente.IsDevelopment())
            opts.Durability.Mode = DurabilityMode.Solo;
    }
}
