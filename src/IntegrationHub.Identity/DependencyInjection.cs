using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Identity.Authentication;
using IntegrationHub.Identity.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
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

        // O pedido do token sai sem o handler de autenticação.
        services.AddHttpClient(KeycloakOptions.ClienteDeToken, (provedor, cliente) =>
            cliente.BaseAddress = EnderecoRaiz(provedor.GetRequiredService<IOptions<KeycloakOptions>>().Value));

        return services.AddInjectableServices(typeof(DependencyInjection).Assembly);
    }

    private static Uri EnderecoRaiz(KeycloakOptions opcoes) => new($"{opcoes.UrlBase.TrimEnd('/')}/");

    private static bool EhHttps(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
}
