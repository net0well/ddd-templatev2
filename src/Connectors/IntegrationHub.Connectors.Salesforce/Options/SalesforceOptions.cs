using System.ComponentModel.DataAnnotations;

namespace IntegrationHub.Connectors.Salesforce.Options;

// As mensagens citam a chave inteira e nunca o valor: a falha da subida vai para o log.
public sealed class SalesforceOptions : IValidatableObject
{
    public const string Secao = "Conectores:Salesforce";
    public const string ClienteDeToken = "salesforce-token";

    // Domínio da org (My Domain): o token e a REST API saem dele.
    [Required(ErrorMessage = $"Informe {Secao}:{nameof(UrlDoDominio)}.")]
    public string UrlDoDominio { get; set; } = string.Empty;

    [Required(ErrorMessage = $"Informe {Secao}:{nameof(VersaoApi)}.")]
    [RegularExpression(@"^v\d+\.\d+$", ErrorMessage = $"{Secao}:{nameof(VersaoApi)} deve seguir o formato v68.0.")]
    public string VersaoApi { get; set; } = "v68.0";

    // Só de User Secrets, AppHost ou cofre; nunca de um appsettings versionado.
    [Required(ErrorMessage = $"Informe {Secao}:{nameof(ClientId)}.")]
    public string ClientId { get; set; } = string.Empty;

    [Required(ErrorMessage = $"Informe {Secao}:{nameof(ClientSecret)}.")]
    public string ClientSecret { get; set; } = string.Empty;

    // A sessão da org dura de 15 min a 24 h; se acabar antes, o 401 faz o conector pedir outro token.
    [Range(typeof(TimeSpan), "00:01:00", "23:00:00")]
    public TimeSpan DuracaoDoToken { get; set; } = TimeSpan.FromMinutes(50);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!EhHttpOuHttps(UrlDoDominio))
            yield return new ValidationResult($"{Secao}:{nameof(UrlDoDominio)} deve ser uma URL absoluta http ou https.", [nameof(UrlDoDominio)]);
    }

    private static bool EhHttpOuHttps(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
