using IntegrationHub.SharedKernel.Rules;

namespace IntegrationHub.Domain.Usuarios.Rules;

// Sem autor (a subida da Api), não há próprio acesso a proteger.
public sealed class ProprioAcessoNaoPodeMudarRule(string? autorId, string alvoId) : IBusinessRule
{
    public string Code => "usuarios.proprio_acesso";
    public string Message => "Não é possível alterar o próprio acesso.";
    public bool IsBroken() => autorId is not null && string.Equals(autorId, alvoId, StringComparison.Ordinal);
}
