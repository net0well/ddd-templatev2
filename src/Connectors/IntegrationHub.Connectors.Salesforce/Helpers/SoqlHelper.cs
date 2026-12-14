namespace IntegrationHub.Connectors.Salesforce.Helpers;

// Todo valor que vem de quem chama entra no SOQL por aqui, entre aspas e escapado.
public static class SoqlHelper
{
    public static string Texto(string valor) => $"'{Escapar(valor)}'";

    // No LIKE, % e _ digitados por quem chama também viram texto.
    public static string ComecaCom(string valor) => $"'{Escapar(valor).Replace("%", "\\%").Replace("_", "\\_")}%'";

    public static string Booleano(bool valor) => valor ? "true" : "false";

    // A barra vem primeiro, para não escapar de novo as barras que as outras trocas acrescentam.
    private static string Escapar(string valor) => valor
        .Replace("\\", "\\\\")
        .Replace("'", "\\'")
        .Replace("\"", "\\\"")
        .Replace("\n", "\\n")
        .Replace("\r", "\\r")
        .Replace("\t", "\\t");
}
