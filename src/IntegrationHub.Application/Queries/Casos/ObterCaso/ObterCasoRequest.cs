using IntegrationHub.Application.Common.Logging;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Queries.Casos.ObterCaso;

public sealed record ObterCasoRequest(string IdCrm, AutorDto Autor)
{
    // O idCrm vem da rota e chega ao log antes da validação: uma quebra nele não abre linha nova.
    public override string ToString() => $"{nameof(ObterCasoRequest)} {{ IdCrm = {LogHelper.UmaLinha(IdCrm)}, Autor = {Autor} }}";
}
