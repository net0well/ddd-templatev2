using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Common.Metrics;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Oportunidades;
using IntegrationHub.Domain.Auditoria;
using Wolverine;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Commands.Oportunidades.AtualizarOportunidade;

public sealed class AtualizarOportunidadeHandler(ICrmOportunidadePort crm, IIntegrationHubMetrics metricas, IMessageBus bus)
{
    [NonTransactional]
    public async Task Handle(AtualizarOportunidadeRequest request)
    {
        var campos = new CamposOportunidadeDto(request.Etapa, request.Valor, request.DataFechamento);
        var registro = RegistrarAuditoriaRequest.Iniciar(
                AcaoAuditoria.Atualizar, ObjetoAuditoria.Oportunidade, request.Autor, AlvoAuditoriaDto.SoId(request.IdCrm))
            with { CamposAlterados = CamposAlterados(campos) };
        try
        {
            // Depois de enviado, o PATCH espera a resposta do Salesforce mesmo se quem chamou desistir.
            var resultado = await crm.AtualizarAsync(request.IdCrm, campos, CancellationToken.None);
            metricas.RegistrarAtualizacaoImediata(ObjetoAuditoria.Oportunidade, resultado);
            if (!resultado.Encontrado)
                throw new NotFoundException("oportunidades.oportunidade_nao_encontrada", "Oportunidade não encontrada no Salesforce.");
            if (resultado.Erro is not null)
                throw new RejeitadoPeloCrmException(resultado.Erro);
        }
        catch (Exception)
        {
            // A atualização falhou: o registro fica como Falha, mesmo se quem chamou desistir da requisição.
            await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Falha }, CancellationToken.None);
            throw;
        }

        // O Salesforce já mudou: o registro sai mesmo se quem chamou desistir da requisição.
        await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Sucesso }, CancellationToken.None);
    }

    // Os nomes dos campos enviados, nunca os valores.
    private static List<string> CamposAlterados(CamposOportunidadeDto campos)
    {
        var nomes = new List<string>();
        if (campos.Etapa is not null)
            nomes.Add("etapa");
        if (campos.Valor is not null)
            nomes.Add("valor");
        if (campos.DataFechamento is not null)
            nomes.Add("dataFechamento");

        return nomes;
    }
}
