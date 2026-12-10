using System.ComponentModel.DataAnnotations;

namespace IntegrationHub.Web.Options;

public sealed class AutenticacaoOptions
{
    public const string Secao = "Autenticacao";

    [Required(ErrorMessage = "Autenticacao:Authority é obrigatória.")]
    public string Authority { get; set; } = string.Empty;

    [Required(ErrorMessage = "Autenticacao:ClientId é obrigatório.")]
    public string ClientId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Autenticacao:ClientSecret é obrigatório.")]
    public string ClientSecret { get; set; } = string.Empty;
}
