using IntegrationHub.Domain.Common;

namespace IntegrationHub.IntegrationTests.Api.Exemplos;

public sealed class EntidadeExemplo : Entity
{
    public void Verificar(IBusinessRule regra) => CheckRule(regra);
}
