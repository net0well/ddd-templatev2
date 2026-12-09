using IntegrationHub.Application;
using IntegrationHub.Connectors.Salesforce;
using IntegrationHub.Infrastructure;
using IntegrationHub.Persistence;

namespace IntegrationHub.Jobs;

public static class DependencyInjection
{
    public static HostApplicationBuilder AddIntegrationHubJobs(this HostApplicationBuilder builder)
    {
        builder.Services.AddSingleton(TimeProvider.System);

        builder.Services
            .AddApplication(builder.Configuration)
            .AddPersistence(builder.Configuration)
            .AddInfrastructure()
            .AddSalesforceConnector();

        return builder;
    }

    public static IHost UseIntegrationHubJobs(this IHost host) => host;
}
