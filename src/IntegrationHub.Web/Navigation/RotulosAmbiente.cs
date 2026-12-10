namespace IntegrationHub.Web.Navigation;

// Nome em português dos ambientes do ASP.NET Core (que não diferencia maiúsculas); outro ambiente aparece com o próprio
// nome.
public static class RotulosAmbiente
{
    private static readonly Dictionary<string, string> Rotulos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Development"] = "Desenvolvimento",
        ["Production"] = "Produção",
    };

    public static string Rotulo(string ambiente) => Rotulos.GetValueOrDefault(ambiente, ambiente);

    // Cor do selo: azul no desenvolvimento e vermelho na produção e em qualquer outro ambiente.
    public static string Cor(string ambiente) => Rotulo(ambiente) == "Desenvolvimento" ? "dev" : "prd";
}
