namespace IntegrationHub.Web.Navegacao;

// Nome em português dos ambientes do ASP.NET Core (que não diferencia maiúsculas); outro ambiente aparece com o próprio
// nome.
public static class RotulosDeAmbiente
{
    private static readonly Dictionary<string, string> Rotulos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Development"] = "Desenvolvimento",
        ["Staging"] = "Homologação",
        ["Production"] = "Produção",
    };

    public static string Rotulo(string ambiente) => Rotulos.GetValueOrDefault(ambiente, ambiente);

    // Cor do selo: azul no desenvolvimento, amarelo na homologação e vermelho na produção e em qualquer outro ambiente.
    public static string Cor(string ambiente) => Rotulo(ambiente) switch
    {
        "Desenvolvimento" => "dev",
        "Homologação" => "hml",
        _ => "prd",
    };
}
