using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Persistence.Context;

namespace IntegrationHub.Persistence.Repositories;

public sealed class RegistroAuditoriaRepository(IntegrationHubDbContext contexto) : IRegistroAuditoriaRepository, IInjectScoped
{
    public void Adicionar(RegistroAuditoria registro) => contexto.RegistrosAuditoria.Add(registro);
}
