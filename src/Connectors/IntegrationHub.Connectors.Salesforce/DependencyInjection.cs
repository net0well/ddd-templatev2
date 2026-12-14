using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Connectors.Salesforce.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace IntegrationHub.Connectors.Salesforce;

public static class DependencyInjection
{
    public static IServiceCollection AddSalesforceConnector(this IServiceCollection services, IConfiguration configuracao)
    {
        services.AddOptions<SalesforceOptions>()
            .Bind(configuracao.GetSection(SalesforceOptions.Secao))
            .ValidateDataAnnotations()
            .Validate<IHostEnvironment>((opcoes, ambiente) => ambiente.IsDevelopment() || EhHttps(opcoes.UrlDoDominio),
                $"{SalesforceOptions.Secao}:{nameof(SalesforceOptions.UrlDoDominio)} deve usar https fora do Development.")
            .ValidateOnStart();

        return services.AddInjectableServices(typeof(DependencyInjection).Assembly);
    }

    private static bool EhHttps(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
}
