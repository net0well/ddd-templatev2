namespace IntegrationHub.Web.Navigation;

// Nomes dos ambientes do ASP.NET Core (que não diferencia maiúsculas): a sigla vai no selo da barra da página de erro.
// Outro ambiente aparece com o próprio nome.
public static class RotulosAmbiente
{
    private static readonly Dictionary<string, string> Siglas = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Development"] = "DEV",
        ["Production"] = "PRD",
    };

    public static string Sigla(string ambiente) => Siglas.GetValueOrDefault(ambiente, ambiente);

    // Cor do selo: azul no desenvolvimento e vermelho na produção e em qualquer outro ambiente.
    public static string Cor(string ambiente) => Sigla(ambiente) == "DEV" ? "dev" : "prd";
}
