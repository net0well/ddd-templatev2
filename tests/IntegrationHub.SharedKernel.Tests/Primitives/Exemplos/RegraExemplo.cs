using IntegrationHub.SharedKernel.Rules;

namespace IntegrationHub.SharedKernel.Tests.Primitives.Exemplos;

public sealed class RegraExemplo(bool quebrada) : IBusinessRule
{
    public string Code => "exemplos.regra_quebrada";
    public string Message => "A regra de exemplo foi quebrada.";
    public bool IsBroken() => quebrada;
}
