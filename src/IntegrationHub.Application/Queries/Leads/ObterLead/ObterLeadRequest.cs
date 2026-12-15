using IntegrationHub.Application.Common.Logging;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Queries.Leads.ObterLead;

public sealed record ObterLeadRequest(string IdCrm, AutorDto Autor)
{
    // O idCrm vem da rota e chega ao log antes da validação: uma quebra nele não abre linha nova.
    public override string ToString() => $"{nameof(ObterLeadRequest)} {{ IdCrm = {LogHelper.UmaLinha(IdCrm)}, Autor = {Autor} }}";
}
