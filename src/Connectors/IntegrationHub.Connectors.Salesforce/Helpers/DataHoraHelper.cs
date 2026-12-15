using System.Globalization;

namespace IntegrationHub.Connectors.Salesforce.Helpers;

public static class DataHoraHelper
{
    // O Salesforce manda "2026-12-09T16:21:33.000+0000", com o offset sem dois-pontos.
    private const string Formato = "yyyy-MM-dd'T'HH:mm:ss.fffzzz";

    public static DateTimeOffset? Converter(string? valor) =>
        string.IsNullOrEmpty(valor)
            ? null
            : DateTimeOffset.ParseExact(valor, Formato, CultureInfo.InvariantCulture).ToUniversalTime();
}
