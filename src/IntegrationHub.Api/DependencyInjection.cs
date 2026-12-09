using IntegrationHub.Api.ErrorHandling;
using IntegrationHub.Application;
using IntegrationHub.Connectors.Salesforce;
using IntegrationHub.Infrastructure;
using IntegrationHub.Infrastructure.Mensageria;
using IntegrationHub.Persistence;
using Wolverine;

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

        builder.Host.UseWolverine(opts => opts.ConfigurarWolverineComum());

        builder.Services.AddControllers();
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<ProblemDetailsExceptionHandler>();

        return builder;
    }

    public static WebApplication UseIntegrationHubApi(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.MapControllers();

        return app;
    }
}
