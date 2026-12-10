using System.ComponentModel.DataAnnotations;

namespace IntegrationHub.Web.Options;

// Endereço do servidor de desenvolvimento do Angular (ng serve). Sem ele, o Web entrega o build que fica no wwwroot.
public sealed class SpaOptions : IValidatableObject
{
    public const string Secao = "Spa";

    public string? UrlDesenvolvimento { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (UrlDesenvolvimento is not null && !UrlHelper.EhAbsoluta(UrlDesenvolvimento))
            yield return new ValidationResult($"{Secao}:{nameof(UrlDesenvolvimento)} deve ser uma URL absoluta http ou https.",
                [nameof(UrlDesenvolvimento)]);
    }
}
