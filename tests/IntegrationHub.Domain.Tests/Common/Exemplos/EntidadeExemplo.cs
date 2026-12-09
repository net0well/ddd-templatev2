using IntegrationHub.Domain.Common;

namespace IntegrationHub.Domain.Tests.Common.Exemplos;

public sealed class EntidadeExemplo : Entity
{
    public void Verificar(IBusinessRule regra) => CheckRule(regra);
}
