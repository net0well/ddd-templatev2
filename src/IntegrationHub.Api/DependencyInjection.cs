using System.Diagnostics;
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
        builder.Services.AddProblemDetails(opcoes => opcoes.CustomizeProblemDetails = CompletarProblemDetails);
        builder.Services.AddExceptionHandler<ProblemDetailsExceptionHandler>();

        return builder;
    }

    public static WebApplication UseIntegrationHubApi(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.MapControllers();

        return app;
    }

    // Todo erro sai com traceId; o que o ASP.NET Core gera sozinho (rota inexistente, corpo inválido) ganha título e código.
    private static void CompletarProblemDetails(ProblemDetailsContext contexto)
    {
        var problema = contexto.ProblemDetails;
        var status = problema.Status ?? contexto.HttpContext.Response.StatusCode;

        if (!problema.Extensions.ContainsKey("codigo"))
        {
            problema.Title = TitulosDeErro.DoStatus(status) ?? problema.Title;
            problema.Extensions["codigo"] = CodigosDeErro.DoStatus(status);
        }

        problema.Extensions["traceId"] = Activity.Current?.Id ?? contexto.HttpContext.TraceIdentifier;
    }
}
