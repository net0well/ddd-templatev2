using IntegrationHub.Web.Components;
using IntegrationHub.Web.Options;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace IntegrationHub.Web;

public static class DependencyInjection
{
    public static WebApplicationBuilder AddIntegrationHubWeb(this WebApplicationBuilder builder)
    {
        AdicionarTelemetria(builder);

        AdicionarOpcoes<AutenticacaoOptions>(builder, AutenticacaoOptions.Secao);
        AdicionarOpcoes<ApiOptions>(builder, ApiOptions.Secao);
        AdicionarOpcoes<StatusOptions>(builder, StatusOptions.Secao);
        AdicionarOpcoes<ObservabilidadeOptions>(builder, ObservabilidadeOptions.Secao);
        AdicionarOpcoes<SwaggerOptions>(builder, SwaggerOptions.Secao);

        builder.Services.AddRazorComponents().AddInteractiveServerComponents();
        builder.Services.AddHealthChecks();

        return builder;
    }

    public static WebApplication UseIntegrationHubWeb(this WebApplication app)
    {
        app.UseAntiforgery();
        MapearHealthCheck(app);
        app.MapStaticAssets();
        app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

        return app;
    }

    // O endpoint OTLP vem da variável padrão OTEL_EXPORTER_OTLP_ENDPOINT.
    private static void AdicionarTelemetria(WebApplicationBuilder builder)
    {
        builder.Services.AddOpenTelemetry()
            .ConfigureResource(recurso => recurso.AddService("integrationhub-web"))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation())
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation())
            .UseOtlpExporter();

        builder.Logging.AddOpenTelemetry(logs =>
        {
            logs.IncludeFormattedMessage = true;
            logs.IncludeScopes = true;
        });

        // O YARP registra em Information o caminho repassado, com a query, que pode trazer dado pessoal.
        builder.Logging.AddFilter("Yarp", LogLevel.Warning);
    }

    // Configuração inválida impede a subida; a mensagem de cada erro nomeia a chave.
    private static void AdicionarOpcoes<TOpcoes>(WebApplicationBuilder builder, string secao) where TOpcoes : class =>
        builder.Services.AddOptions<TOpcoes>()
            .Bind(builder.Configuration.GetSection(secao))
            .ValidateDataAnnotations()
            .ValidateOnStart();

    // Anônimo e sem checar nada: responde só Healthy enquanto o processo está de pé.
    private static void MapearHealthCheck(WebApplication app) =>
        app.MapHealthChecks("/alive", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
}
