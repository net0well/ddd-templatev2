using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Common.Metrics;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Contas;
using IntegrationHub.Domain.Auditoria;
using Wolverine;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Commands.Contas.AtualizarConta;

public sealed class AtualizarContaHandler(ICrmContaPort crm, IIntegrationHubMetrics metricas, IMessageBus bus)
{
    [NonTransactional]
    public async Task Handle(AtualizarContaRequest request)
    {
        var campos = new CamposContaDto(request.Nome, request.Telefone, request.Site, request.Setor);
        var registro = RegistrarAuditoriaRequest.Iniciar(
                AcaoAuditoria.Atualizar, ObjetoAuditoria.Conta, request.Autor, AlvoAuditoriaDto.SoId(request.IdCrm))
            with { CamposAlterados = CamposAlterados(campos) };
        try
        {
            // Depois de enviado, o PATCH espera a resposta do Salesforce mesmo se quem chamou desistir.
            var resultado = await crm.AtualizarAsync(request.IdCrm, campos, CancellationToken.None);
            metricas.RegistrarAtualizacaoImediata(ObjetoAuditoria.Conta, resultado);
            if (!resultado.Encontrado)
                throw new NotFoundException("contas.conta_nao_encontrada", "Conta não encontrada no Salesforce.");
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
    private static List<string> CamposAlterados(CamposContaDto campos)
    {
        var nomes = new List<string>();
        if (campos.Nome is not null)
            nomes.Add("nome");
        if (campos.Telefone is not null)
            nomes.Add("telefone");
        if (campos.Site is not null)
            nomes.Add("site");
        if (campos.Setor is not null)
            nomes.Add("setor");

        return nomes;
    }
}
