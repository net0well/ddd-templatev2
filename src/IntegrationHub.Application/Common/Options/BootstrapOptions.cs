namespace IntegrationHub.Application.Common.Options;

// Sem validação na subida: a falta só importa quando o realm não tem hub.admin ativo. A senha vem só de segredo.
public sealed class BootstrapOptions
{
    public const string Secao = "Bootstrap";

    public string? EmailAdministrador { get; set; }

    public string? SenhaTemporaria { get; set; }
}
