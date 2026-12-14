using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Leads;
using IntegrationHub.Domain.Auditoria;
using Wolverine;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Queries.Leads.ObterLead;

public sealed class ObterLeadHandler(ICrmLeadPort crm, IMessageBus bus)
{
    [NonTransactional]
    public async Task<LeadDto> Handle(ObterLeadRequest request, CancellationToken cancellationToken)
    {
        var registro = RegistrarAuditoriaRequest.Iniciar(
            AcaoAuditoria.Consultar, ObjetoAuditoria.Lead, request.Autor, AlvoAuditoriaDto.SoId(request.IdCrm));
        LeadDto lead;
        try
        {
            lead = await crm.ObterAsync(request.IdCrm, cancellationToken)
                ?? throw new NotFoundException("leads.lead_nao_encontrado", "Lead não encontrado no Salesforce.");
        }
        catch (Exception)
        {
            // A consulta falhou: o registro fica como Falha, mesmo se quem chamou desistir da requisição.
            await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Falha }, CancellationToken.None);
            throw;
        }

        // A leitura terminou: o registro sai mesmo se quem chamou desistir da requisição.
        await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Sucesso }, CancellationToken.None);

        return lead;
    }
}
