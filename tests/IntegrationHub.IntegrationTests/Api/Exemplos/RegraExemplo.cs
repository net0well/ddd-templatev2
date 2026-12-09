using IntegrationHub.SharedKernel.Rules;

namespace IntegrationHub.IntegrationTests.Api.Exemplos;

public sealed class RegraExemplo : IBusinessRule
{
    public const string Codigo = "exemplos.regra_quebrada";
    public const string Mensagem = "A regra de exemplo foi quebrada.";

    public string Code => Codigo;
    public string Message => Mensagem;
    public bool IsBroken() => true;
}
