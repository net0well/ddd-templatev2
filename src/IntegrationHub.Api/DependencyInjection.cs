using System.Diagnostics;
using IntegrationHub.Api.Authorization;
using IntegrationHub.Api.ErrorHandling;
using IntegrationHub.Application;
using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Connectors.Salesforce;
using IntegrationHub.Infrastructure;
using IntegrationHub.Infrastructure.Mensageria;
using IntegrationHub.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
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
            .AddSalesforceConnector()
            .AddInjectableServices(typeof(DependencyInjection).Assembly);

        builder.Host.UseWolverine(opts => opts.ConfigurarWolverineComum());

        builder.Services.AddControllers();
        builder.Services.AddProblemDetails(opcoes => opcoes.CustomizeProblemDetails = CompletarProblemDetails);
        builder.Services.AddExceptionHandler<ProblemDetailsExceptionHandler>();

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(opcoes =>
            {
                opcoes.Authority = builder.Configuration["Autenticacao:Authority"];
                opcoes.Audience = builder.Configuration["Autenticacao:Audience"];
                opcoes.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
                opcoes.MapInboundClaims = false;
                opcoes.TokenValidationParameters.NameClaimType = "preferred_username";
                opcoes.TokenValidationParameters.RoleClaimType = "role";
            });

        // Rota nova nasce protegida: sem policy declarada, ainda exige usuário autenticado.
        builder.Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Politicas.CrmLeitura, politica => politica.RequireRole(Politicas.CrmLeitura))
            .AddPolicy(Politicas.CrmAtualizacao, politica => politica.RequireRole(Politicas.CrmAtualizacao))
            .AddPolicy(Politicas.CrmSincronizacao, politica => politica.RequireRole(Politicas.CrmSincronizacao))
            .AddPolicy(Politicas.CrmExportacao, politica => politica.RequireRole(Politicas.CrmExportacao))
            .AddPolicy(Politicas.HubAdmin, politica => politica.RequireRole(Politicas.HubAdmin));

        return builder;
    }

    public static WebApplication UseIntegrationHubApi(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseAuthentication();
        app.UseAuthorization();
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
