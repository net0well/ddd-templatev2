using System.ComponentModel.DataAnnotations;

namespace IntegrationHub.Identity.Options;

public sealed class KeycloakOptions : IValidatableObject
{
    public const string Secao = "Identidade:Keycloak";
    public const string ClienteDeToken = "keycloak-token";

    // Endereço raiz do Keycloak: o token e a Admin API saem dele, e a audiência da Admin API depende dele.
    [Required]
    public string UrlBase { get; set; } = string.Empty;

    [Required]
    public string Realm { get; set; } = "integrationhub";

    [Required]
    public string ClientId { get; set; } = "integrationhub-gestao-usuarios";

    [Required]
    public string ClientSecret { get; set; } = string.Empty;

    // Abaixo dos 5 minutos do access token do realm.
    [Range(typeof(TimeSpan), "00:01:00", "00:04:00")]
    public TimeSpan DuracaoDoToken { get; set; } = TimeSpan.FromMinutes(4);

    [Range(100, 5000)]
    public int MaximoUsuarios { get; set; } = 1000;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!EhHttpOuHttps(UrlBase))
            yield return new ValidationResult($"{Secao}:{nameof(UrlBase)} deve ser uma URL absoluta http ou https.", [nameof(UrlBase)]);
    }

    private static bool EhHttpOuHttps(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
