using IntegrationHub.Application.Common.Pagination;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Abstractions;

public interface IRegistroAuditoriaQueries
{
    Task<PagedResponse<RegistroAuditoriaDto>> ListarAsync(FiltroAuditoriaDto filtro, int pagina, int tamanhoPagina, CancellationToken cancellationToken);
}
