using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Common.Metrics;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Contatos;
using IntegrationHub.Domain.Auditoria;
using Wolverine;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Commands.Contatos.AtualizarContato;

public sealed class AtualizarContatoHandler(ICrmContatoPort crm, IIntegrationHubMetrics metricas, IMessageBus bus)
{
    [NonTransactional]
    public async Task Handle(AtualizarContatoRequest request)
    {
        var campos = new CamposContatoDto(request.Email, request.Telefone, request.Cargo);
        var registro = RegistrarAuditoriaRequest.Iniciar(
                AcaoAuditoria.Atualizar, ObjetoAuditoria.Contato, request.Autor, AlvoAuditoriaDto.SoId(request.IdCrm))
            with { CamposAlterados = CamposAlterados(campos) };
        try
        {
            // Depois de enviado, o PATCH espera a resposta do Salesforce mesmo se quem chamou desistir.
            var resultado = await crm.AtualizarAsync(request.IdCrm, campos, CancellationToken.None);
            metricas.RegistrarAtualizacaoImediata(ObjetoAuditoria.Contato, resultado);
            if (!resultado.Encontrado)
                throw new NotFoundException("contatos.contato_nao_encontrado", "Contato não encontrado no Salesforce.");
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
    private static List<string> CamposAlterados(CamposContatoDto campos)
    {
        var nomes = new List<string>();
        if (campos.Email is not null)
            nomes.Add("email");
        if (campos.Telefone is not null)
            nomes.Add("telefone");
        if (campos.Cargo is not null)
            nomes.Add("cargo");

        return nomes;
    }
}
