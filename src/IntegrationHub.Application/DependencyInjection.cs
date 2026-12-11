using System.Globalization;
using FluentValidation;
using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Application.Common.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, IConfiguration configuracao)
    {
        services.AddOptions<SincronismoOptions>()
            .Bind(configuracao.GetSection(SincronismoOptions.Secao))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<AtualizacoesEmLoteOptions>()
            .Bind(configuracao.GetSection(AtualizacoesEmLoteOptions.Secao))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<ExportacoesOptions>()
            .Bind(configuracao.GetSection(ExportacoesOptions.Secao))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<BootstrapOptions>()
            .Bind(configuracao.GetSection(BootstrapOptions.Secao));

        ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("pt-BR");

        return services.AddInjectableServices(typeof(DependencyInjection).Assembly);
    }
}
