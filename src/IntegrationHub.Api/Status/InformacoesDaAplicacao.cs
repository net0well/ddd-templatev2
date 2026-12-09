using System.Globalization;
using System.Reflection;
using IntegrationHub.Application.Abstractions;
using IntegrationHub.Application.Common.Lifetimes;

namespace IntegrationHub.Api.Status;

// A versão (com o commit) e a data da versão são gravadas no assembly da Api pelo build.
public sealed class InformacoesDaAplicacao(IHostEnvironment ambiente) : IInformacoesDaAplicacao, IInjectSingleton
{
    public const string ChaveDaDataDaVersao = "DataDaVersao";

    private static readonly Assembly AssemblyDaApi = typeof(InformacoesDaAplicacao).Assembly;

    public string Aplicacao => "IntegrationHub";

    public string Ambiente => ambiente.EnvironmentName;

    public string Versao { get; } =
        AssemblyDaApi.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? string.Empty;

    public DateTimeOffset? DataDaVersao { get; } = LerDataDaVersao();

    private static DateTimeOffset? LerDataDaVersao() =>
        AssemblyDaApi.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(metadado => metadado.Key == ChaveDaDataDaVersao)?.Value is { Length: > 0 } valor
            ? DateTimeOffset.Parse(valor, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal)
            : null;
}
