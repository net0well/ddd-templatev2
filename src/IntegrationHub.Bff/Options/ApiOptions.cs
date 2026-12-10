using System.ComponentModel.DataAnnotations;

namespace IntegrationHub.Bff.Options;

public sealed class ApiOptions : IValidatableObject
{
    public const string Secao = "Api";

    public string UrlBase { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!UrlHelper.EhAbsoluta(UrlBase))
            yield return new ValidationResult($"{Secao}:{nameof(UrlBase)} deve ser uma URL absoluta http ou https.", [nameof(UrlBase)]);
    }
}
