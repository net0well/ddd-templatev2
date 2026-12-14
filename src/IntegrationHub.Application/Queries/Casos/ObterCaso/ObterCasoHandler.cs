using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Casos;
using IntegrationHub.Domain.Auditoria;
using Wolverine;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Queries.Casos.ObterCaso;

public sealed class ObterCasoHandler(ICrmCasoPort crm, IMessageBus bus)
{
    [NonTransactional]
    public async Task<CasoDto> Handle(ObterCasoRequest request, CancellationToken cancellationToken)
    {
        var registro = RegistrarAuditoriaRequest.Iniciar(
            AcaoAuditoria.Consultar, ObjetoAuditoria.Caso, request.Autor, AlvoAuditoriaDto.SoId(request.IdCrm));
        CasoDto caso;
        try
        {
            caso = await crm.ObterAsync(request.IdCrm, cancellationToken)
                ?? throw new NotFoundException("casos.caso_nao_encontrado", "Caso não encontrado no Salesforce.");
        }
        catch (Exception)
        {
            // A consulta falhou: o registro fica como Falha, mesmo se quem chamou desistir da requisição.
            await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Falha }, CancellationToken.None);
            throw;
        }

        // A leitura terminou: o registro sai mesmo se quem chamou desistir da requisição.
        await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Sucesso }, CancellationToken.None);

        return caso;
    }
}
