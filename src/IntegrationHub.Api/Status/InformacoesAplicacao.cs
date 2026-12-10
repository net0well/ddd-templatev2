using System.Globalization;
using System.Reflection;
using IntegrationHub.Application.Abstractions;
using IntegrationHub.Application.Common.Lifetimes;

namespace IntegrationHub.Api.Status;

// A versão (com o commit) e a data da versão são gravadas no assembly da Api pelo build.
public sealed class InformacoesAplicacao(IHostEnvironment ambiente) : IInformacoesAplicacao, IInjectSingleton
{
    public const string ChaveDaDataDaVersao = "DataDaVersao";

    private const string PrefixoDosConectores = "IntegrationHub.Connectors.";

    private static readonly Assembly AssemblyDaApi = typeof(InformacoesAplicacao).Assembly;

    public string Aplicacao => "IntegrationHub";

    public string Ambiente => ambiente.EnvironmentName;

    public string Versao { get; } =
        AssemblyDaApi.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? string.Empty;

    public DateTimeOffset? DataDaVersao { get; } = LerDataDaVersao();

    public IReadOnlyList<string> Conectores { get; } = LerConectores(AssemblyDaApi.GetReferencedAssemblies());

    // Conector novo entra sozinho: basta a Api passar a usar o assembly IntegrationHub.Connectors.<Nome>.
    public static IReadOnlyList<string> LerConectores(IEnumerable<AssemblyName> referencias) =>
        referencias
            .Select(referencia => referencia.Name ?? string.Empty)
            .Where(nome => nome.StartsWith(PrefixoDosConectores, StringComparison.Ordinal))
            .Select(nome => nome[PrefixoDosConectores.Length..])
            .Order(StringComparer.Ordinal)
            .ToList();

    private static DateTimeOffset? LerDataDaVersao() =>
        AssemblyDaApi.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(metadado => metadado.Key == ChaveDaDataDaVersao)?.Value is { Length: > 0 } valor
            ? DateTimeOffset.Parse(valor, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal)
            : null;
}
