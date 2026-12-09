using IntegrationHub.Application.Common.Lifetimes;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Connectors.Salesforce;

public static class DependencyInjection
{
    public static IServiceCollection AddSalesforceConnector(this IServiceCollection services) =>
        services.AddInjectableServices(typeof(DependencyInjection).Assembly);
}
