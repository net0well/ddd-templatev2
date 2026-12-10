using System.ComponentModel.DataAnnotations;

namespace IntegrationHub.Bff.Options;

public sealed class ObservabilidadeOptions : IValidatableObject
{
    public const string Secao = "Observabilidade";

    public IReadOnlyList<LinkObservabilidade> Links { get; set; } = [];

    // A mensagem traz a chave do link com a posição, como na configuração (Observabilidade:Links:0:Url).
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        for (var posicao = 0; posicao < Links.Count; posicao++)
        {
            var chave = $"{Secao}:{nameof(Links)}:{posicao}";

            if (string.IsNullOrWhiteSpace(Links[posicao].Nome))
                yield return new ValidationResult($"{chave}:{nameof(LinkObservabilidade.Nome)} é obrigatório.", [nameof(Links)]);

            if (!UrlHelper.EhAbsoluta(Links[posicao].Url))
                yield return new ValidationResult($"{chave}:{nameof(LinkObservabilidade.Url)} deve ser uma URL absoluta http ou https.", [nameof(Links)]);
        }
    }
}
