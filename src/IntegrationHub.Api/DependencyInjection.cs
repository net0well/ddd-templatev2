using IntegrationHub.Application;
using IntegrationHub.Connectors.Salesforce;
using IntegrationHub.Infrastructure;
using IntegrationHub.Persistence;

namespace IntegrationHub.Api;

public static class DependencyInjection
{
    public static WebApplicationBuilder AddIntegrationHubApi(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton(TimeProvider.System);

        builder.Services
            .AddApplication(builder.Configuration)
            .AddPersistence(builder.Configuration)
            .AddInfrastructure()
            .AddSalesforceConnector();

        return builder;
    }

    public static WebApplication UseIntegrationHubApi(this WebApplication app) => app;
}
