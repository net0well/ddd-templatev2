using System.ComponentModel.DataAnnotations;

namespace IntegrationHub.Web.Options;

public sealed class ObservabilidadeOptions : IValidatableObject
{
    public const string Secao = "Observabilidade";

    public IReadOnlyList<LinkDeObservabilidade> Links { get; set; } = [];

    // A mensagem traz a chave do link com a posição, como na configuração (Observabilidade:Links:0:Url).
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        for (var posicao = 0; posicao < Links.Count; posicao++)
        {
            var chave = $"{Secao}:{nameof(Links)}:{posicao}";

            if (string.IsNullOrWhiteSpace(Links[posicao].Nome))
                yield return new ValidationResult($"{chave}:{nameof(LinkDeObservabilidade.Nome)} é obrigatório.", [nameof(Links)]);

            if (!UrlHttp.EhAbsoluta(Links[posicao].Url))
                yield return new ValidationResult($"{chave}:{nameof(LinkDeObservabilidade.Url)} deve ser uma URL absoluta http ou https.", [nameof(Links)]);
        }
    }
}
