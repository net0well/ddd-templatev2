using IntegrationHub.SharedKernel.Primitives;
using IntegrationHub.SharedKernel.Rules;

namespace IntegrationHub.IntegrationTests.Api.Exemplos;

public sealed class EntidadeExemplo : Entity
{
    public void Verificar(IBusinessRule regra) => CheckRule(regra);
}
