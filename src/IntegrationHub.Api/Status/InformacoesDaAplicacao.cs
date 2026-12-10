using System.Globalization;
using System.Reflection;
using IntegrationHub.Application.Abstractions;
using IntegrationHub.Application.Common.Lifetimes;

namespace IntegrationHub.Api.Status;

// A versão (com o commit) e a data da versão são gravadas no assembly da Api pelo build.
public sealed class InformacoesDaAplicacao(IHostEnvironment ambiente) : IInformacoesDaAplicacao, IInjectSingleton
{
    public const string ChaveDaDataDaVersao = "DataDaVersao";

    private const string PrefixoDosConectores = "IntegrationHub.Connectors.";

    private static readonly Assembly AssemblyDaApi = typeof(InformacoesDaAplicacao).Assembly;

    public string Aplicacao => "IntegrationHub";

    public string Ambiente => ambiente.EnvironmentName;

    public string Versao { get; } =
        AssemblyDaApi.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? string.Empty;

    public DateTimeOffset? DataDaVersao { get; } = LerDataDaVersao();

    public IReadOnlyList<string> Conectores { get; } = LerConectores();

    private static DateTimeOffset? LerDataDaVersao() =>
        AssemblyDaApi.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(metadado => metadado.Key == ChaveDaDataDaVersao)?.Value is { Length: > 0 } valor
            ? DateTimeOffset.Parse(valor, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal)
            : null;

    // Conector novo entra sozinho: basta a Api passar a usar o assembly IntegrationHub.Connectors.<Nome>.
    private static List<string> LerConectores() =>
        AssemblyDaApi.GetReferencedAssemblies()
            .Select(referencia => referencia.Name ?? string.Empty)
            .Where(nome => nome.StartsWith(PrefixoDosConectores, StringComparison.Ordinal))
            .Select(nome => nome[PrefixoDosConectores.Length..])
            .Order(StringComparer.Ordinal)
            .ToList();
}
