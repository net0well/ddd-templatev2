using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Identity.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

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

        return services.AddInjectableServices(typeof(DependencyInjection).Assembly);
    }

    private static bool EhHttps(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
}
