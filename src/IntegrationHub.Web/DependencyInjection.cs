using IntegrationHub.Web.Components;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace IntegrationHub.Web;

public static class DependencyInjection
{
    public static WebApplicationBuilder AddIntegrationHubWeb(this WebApplicationBuilder builder)
    {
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

    // Anônimo e sem checar nada: responde só Healthy enquanto o processo está de pé.
    private static void MapearHealthCheck(WebApplication app) =>
        app.MapHealthChecks("/alive", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
}
