using IntegrationHub.Application.TransferObjects.Common;
using IntegrationHub.Domain.Auditoria;

namespace IntegrationHub.Application.Common.Metrics;

public interface IIntegrationHubMetrics
{
    void RegistrarTokenSalesforce();

    void RegistrarUsoApiSalesforce(long usada, long limite);

    void RegistrarAtualizacaoImediata(ObjetoAuditoria objeto, ResultadoAtualizacaoRegistroDto resultado);
}
