using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Identity.Authentication;
using IntegrationHub.Identity.Http;
using IntegrationHub.Identity.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Identity;

public static class DependencyInjection
{
    public static IServiceCollection AddKeycloakIdentity(this IServiceCollection services, IConfiguration configuracao)
    {
        services.AddOptions<KeycloakOptions>()
            .Bind(configuracao.GetSection(KeycloakOptions.Secao))
            .ValidateDataAnnotations()
            .Validate<IHostEnvironment>((opcoes, ambiente) => ambiente.IsDevelopment() || EhHttps(opcoes.UrlBase),
                $"{KeycloakOptions.Secao}:{nameof(KeycloakOptions.UrlBase)} deve usar https fora do Development.")
            .ValidateOnStart();

        services.AddHybridCache();
        services.AddTransient<KeycloakAutenticacaoHandler>();
        services.AddTransient<KeycloakIndisponivelHandler>();

        // O pedido do token sai sem o handler de autenticação, mas com os mesmos limites de tempo.
        services.AddHttpClient(KeycloakOptions.ClienteDeToken, (provedor, cliente) => cliente.BaseAddress = EnderecoRaiz(Opcoes(provedor)))
            .AddStandardResilienceHandler(ConfigurarResiliencia);

        services.AddHttpClient<KeycloakAdminClient>((provedor, cliente) =>
                cliente.BaseAddress = new Uri(EnderecoRaiz(Opcoes(provedor)), $"admin/realms/{Uri.EscapeDataString(Opcoes(provedor).Realm)}/"))
            .AddHttpMessageHandler<KeycloakIndisponivelHandler>()
            .AddHttpMessageHandler<KeycloakAutenticacaoHandler>()
            .AddStandardResilienceHandler(ConfigurarResiliencia);

        return services.AddInjectableServices(typeof(DependencyInjection).Assembly);
    }

    // Só o GET é repetido: escrita nunca vai duas vezes ao Keycloak.
    private static void ConfigurarResiliencia(HttpStandardResilienceOptions resiliencia)
    {
        resiliencia.Retry.MaxRetryAttempts = 2;
        resiliencia.Retry.DisableForUnsafeHttpMethods();
        resiliencia.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
        resiliencia.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(10);
    }

    private static KeycloakOptions Opcoes(IServiceProvider provedor) => provedor.GetRequiredService<IOptions<KeycloakOptions>>().Value;

    private static Uri EnderecoRaiz(KeycloakOptions opcoes) => new($"{opcoes.UrlBase.TrimEnd('/')}/");

    private static bool EhHttps(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
}
