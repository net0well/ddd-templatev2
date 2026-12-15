using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Pagination;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Leads;
using IntegrationHub.Domain.Auditoria;
using Wolverine;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Queries.Leads.ListarLeads;

public sealed class ListarLeadsHandler(ICrmLeadPort crm, IMessageBus bus)
{
    [NonTransactional]
    public async Task<PagedResponse<LeadDto>> Handle(ListarLeadsRequest request, CancellationToken cancellationToken)
    {
        // A lista não tem alvo, e o registro não guarda filtros nem a página.
        var registro = RegistrarAuditoriaRequest.Iniciar(
            AcaoAuditoria.Consultar, ObjetoAuditoria.Lead, request.Autor, new AlvoAuditoriaDto(null, null, null));
        PagedResponse<LeadDto> pagina;
        try
        {
            // Um lead a mais só indica que existe próxima página.
            var leads = await crm.ListarAsync(
                request.Nome, request.Status, (request.Pagina - 1) * request.TamanhoPagina, request.TamanhoPagina + 1, cancellationToken);
            pagina = PagedResponse<LeadDto>.Criar(leads, request.Pagina, request.TamanhoPagina);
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
