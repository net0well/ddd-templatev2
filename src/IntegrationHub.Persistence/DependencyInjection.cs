using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Persistence.Context;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Persistence;

public static class DependencyInjection
{
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuracao)
    {
        // Opções singleton: o Wolverine monta o DbContext do handler com transação sem buscar no contêiner.
        services.AddDbContext<IntegrationHubDbContext>(
            opcoes => IntegrationHubDbContextOptions.Configurar(
                opcoes, configuracao.GetConnectionString(IntegrationHubDbContextOptions.NomeDaConnectionString)),
            optionsLifetime: ServiceLifetime.Singleton);

        return services.AddInjectableServices(typeof(DependencyInjection).Assembly);
    }
}
