using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Application.Common.Lifetimes;

public static class InjectableServicesExtensions
{
    public static IServiceCollection AddInjectableServices(this IServiceCollection services, Assembly assembly) =>
        services.Scan(scan => scan
            .FromAssemblies(assembly)
            .AddClasses(classes => classes.AssignableTo<IInjectScoped>())
                .AsImplementedInterfaces(tipo => tipo != typeof(IInjectScoped))
                .WithScopedLifetime()
            .AddClasses(classes => classes.AssignableTo<IInjectTransient>())
                .AsImplementedInterfaces(tipo => tipo != typeof(IInjectTransient))
                .WithTransientLifetime()
            .AddClasses(classes => classes.AssignableTo<IInjectSingleton>())
                .AsImplementedInterfaces(tipo => tipo != typeof(IInjectSingleton))
                .WithSingletonLifetime());
}
