using IntegrationHub.Application.Common.Lifetimes;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;
using Wolverine.FluentValidation;

namespace IntegrationHub.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services) =>
        services.AddInjectableServices(typeof(DependencyInjection).Assembly);

    // Configuração do Wolverine igual na Api e no Jobs.
    public static void ConfigurarWolverineComum(this WolverineOptions opts)
    {
        opts.UseFluentValidation();
        opts.Discovery.IncludeAssembly(typeof(Application.DependencyInjection).Assembly);
    }
}
