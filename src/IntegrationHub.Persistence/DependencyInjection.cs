using IntegrationHub.Application.Common.Lifetimes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Persistence;

public static class DependencyInjection
{
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuracao)
    {
        services.AddDbContext<IntegrationHubDbContext>(opcoes => IntegrationHubDbContextOptions.Configurar(
            opcoes, configuracao.GetConnectionString(IntegrationHubDbContextOptions.NomeDaConnectionString)));

        return services.AddInjectableServices(typeof(DependencyInjection).Assembly);
    }
}
