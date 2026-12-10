namespace IntegrationHub.Web.Components.Tema;

// Tema guardado no navegador: a escolha do usuário (cookie "tema") e o último tema do sistema visto (cookie
// "tema-sistema"). O App lê os dois na pré-renderização para a página já sair com as cores certas; nulo é cookie ausente.
public sealed record PreferenciaDeTema(bool? Escolha, bool? Sistema)
{
    public const string CookieDaEscolha = "tema";
    public const string CookieDoSistema = "tema-sistema";

    public static PreferenciaDeTema Nenhuma { get; } = new(null, null);

    // A escolha do usuário vale mais que o tema do sistema; sem nenhum dos dois, claro.
    public bool Escuro => Escolha ?? Sistema ?? false;

    public static PreferenciaDeTema DosCookies(IRequestCookieCollection cookies) =>
        new(Ler(cookies[CookieDaEscolha]), Ler(cookies[CookieDoSistema]));

    public static string Valor(bool escuro) => escuro ? "escuro" : "claro";

    private static bool? Ler(string? valor) => valor switch
    {
        "escuro" => true,
        "claro" => false,
        _ => null,
    };
}
