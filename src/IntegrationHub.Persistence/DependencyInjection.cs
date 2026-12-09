using IntegrationHub.Application.Common.Lifetimes;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Persistence;

public static class DependencyInjection
{
    public static IServiceCollection AddPersistence(this IServiceCollection services) =>
        services.AddInjectableServices(typeof(DependencyInjection).Assembly);
}
