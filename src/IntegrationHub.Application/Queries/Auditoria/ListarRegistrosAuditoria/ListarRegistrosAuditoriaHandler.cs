using IntegrationHub.Application.Abstractions;
using IntegrationHub.Application.Common.Pagination;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Queries.Auditoria.ListarRegistrosAuditoria;

public sealed class ListarRegistrosAuditoriaHandler(IRegistroAuditoriaQueries registros, TimeProvider relogio)
{
    private static readonly TimeSpan PeriodoPadrao = TimeSpan.FromDays(7);

    // Sem período informado, os últimos 7 dias até agora.
    public Task<PagedResponse<RegistroAuditoriaDto>> Handle(ListarRegistrosAuditoriaRequest request, CancellationToken cancellationToken)
    {
        var agora = relogio.GetUtcNow();
        var filtro = new FiltroAuditoriaDto(request.De ?? agora - PeriodoPadrao, request.Ate ?? agora, request.Acao, request.Autor);

        return registros.ListarAsync(filtro, request.Pagina, request.TamanhoPagina, cancellationToken);
    }
}
