using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Connectors.Salesforce.Authentication;
using IntegrationHub.Connectors.Salesforce.Http;
using IntegrationHub.Connectors.Salesforce.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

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

        services.AddHybridCache();
        services.AddTransient<SalesforceIndisponivelHandler>();
        services.AddTransient<SalesforceAutenticacaoHandler>();
        services.AddTransient<SalesforceUsoApiHandler>();

        // O pedido do token sai sem o handler de autenticação, mas com os mesmos limites de tempo.
        services.AddHttpClient(SalesforceOptions.ClienteDeToken, (provedor, cliente) => cliente.BaseAddress = EnderecoRaiz(Opcoes(provedor)))
            .AddStandardResilienceHandler(ConfigurarResiliencia);

        // De fora para dentro: indisponibilidade, autenticação, uso da API e resiliência.
        services.AddHttpClient<SalesforceClient>((provedor, cliente) =>
                cliente.BaseAddress = new Uri(EnderecoRaiz(Opcoes(provedor)), $"services/data/{Opcoes(provedor).VersaoApi}/"))
            .AddHttpMessageHandler<SalesforceIndisponivelHandler>()
            .AddHttpMessageHandler<SalesforceAutenticacaoHandler>()
            .AddHttpMessageHandler<SalesforceUsoApiHandler>()
            .AddStandardResilienceHandler(ConfigurarResiliencia);

        return services.AddInjectableServices(typeof(DependencyInjection).Assembly);
    }

    // Só o GET é repetido: o PATCH e o pedido de token nunca vão duas vezes ao Salesforce.
    private static void ConfigurarResiliencia(HttpStandardResilienceOptions resiliencia)
    {
        resiliencia.Retry.MaxRetryAttempts = 2;
        resiliencia.Retry.DisableForUnsafeHttpMethods();
        resiliencia.AttemptTimeout.Timeout = TimeSpan.FromSeconds(10);
        resiliencia.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(30);
    }

    private static SalesforceOptions Opcoes(IServiceProvider provedor) => provedor.GetRequiredService<IOptions<SalesforceOptions>>().Value;

    private static Uri EnderecoRaiz(SalesforceOptions opcoes) => new($"{opcoes.UrlDoDominio.TrimEnd('/')}/");

    private static bool EhHttps(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
}
