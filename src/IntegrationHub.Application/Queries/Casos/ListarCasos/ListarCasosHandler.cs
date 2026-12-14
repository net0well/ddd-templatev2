using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Pagination;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Casos;
using IntegrationHub.Domain.Auditoria;
using Wolverine;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Queries.Casos.ListarCasos;

public sealed class ListarCasosHandler(ICrmCasoPort crm, IMessageBus bus)
{
    [NonTransactional]
    public async Task<PagedResponse<CasoDto>> Handle(ListarCasosRequest request, CancellationToken cancellationToken)
    {
        // A lista não tem alvo, e o registro não guarda filtros nem a página.
        var registro = RegistrarAuditoriaRequest.Iniciar(
            AcaoAuditoria.Consultar, ObjetoAuditoria.Caso, request.Autor, new AlvoAuditoriaDto(null, null, null));
        PagedResponse<CasoDto> pagina;
        try
        {
            // Um caso a mais só indica que existe próxima página.
            var casos = await crm.ListarAsync(
                request.ContaIdCrm, request.Status, (request.Pagina - 1) * request.TamanhoPagina, request.TamanhoPagina + 1, cancellationToken);
            pagina = PagedResponse<CasoDto>.Criar(casos, request.Pagina, request.TamanhoPagina);
        }
        catch (Exception)
        {
            // A consulta falhou: o registro fica como Falha, mesmo se quem chamou desistir da requisição.
            await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Falha }, CancellationToken.None);
            throw;
        }

        // A leitura terminou: o registro sai mesmo se quem chamou desistir da requisição.
        await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Sucesso }, CancellationToken.None);

        return pagina;
    }
}
