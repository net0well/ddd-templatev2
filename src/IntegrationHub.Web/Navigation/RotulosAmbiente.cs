namespace IntegrationHub.Web.Navigation;

// Nomes dos ambientes do ASP.NET Core (que não diferencia maiúsculas): o rótulo em português vai no Resumo e a sigla no
// selo da barra. Outro ambiente aparece com o próprio nome nos dois.
public static class RotulosAmbiente
{
    private static readonly Dictionary<string, string> Rotulos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Development"] = "Desenvolvimento",
        ["Production"] = "Produção",
    };

    private static readonly Dictionary<string, string> Siglas = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Development"] = "DEV",
        ["Production"] = "PRD",
    };

    public static string Rotulo(string ambiente) => Rotulos.GetValueOrDefault(ambiente, ambiente);

    public static string Sigla(string ambiente) => Siglas.GetValueOrDefault(ambiente, ambiente);

    // Cor do selo: azul no desenvolvimento e vermelho na produção e em qualquer outro ambiente.
    public static string Cor(string ambiente) => Sigla(ambiente) == "DEV" ? "dev" : "prd";
}
