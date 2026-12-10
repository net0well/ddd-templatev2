namespace IntegrationHub.Persistence.Helpers;

public static class LikeHelper
{
    public const string Escape = "\\";

    // A barra é escapada antes, para não escapar de novo as barras acrescentadas para % e _.
    public static string ComecaCom(string texto) =>
        texto.Replace(Escape, Escape + Escape, StringComparison.Ordinal)
            .Replace("%", Escape + "%", StringComparison.Ordinal)
            .Replace("_", Escape + "_", StringComparison.Ordinal) + "%";
}
