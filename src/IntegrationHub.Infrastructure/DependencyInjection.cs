using IntegrationHub.Application.Common.Lifetimes;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services) =>
        services.AddServicosMarcados(typeof(DependencyInjection).Assembly);
}
