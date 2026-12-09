using IntegrationHub.Application.Common.Lifetimes;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services) =>
        services.AddInjectableServices(typeof(DependencyInjection).Assembly);
}
