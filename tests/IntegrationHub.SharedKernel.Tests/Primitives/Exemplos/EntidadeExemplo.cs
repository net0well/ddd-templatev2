using IntegrationHub.SharedKernel.Primitives;
using IntegrationHub.SharedKernel.Rules;

namespace IntegrationHub.SharedKernel.Tests.Primitives.Exemplos;

public sealed class EntidadeExemplo : Entity
{
    public void Verificar(IBusinessRule regra) => CheckRule(regra);
}
