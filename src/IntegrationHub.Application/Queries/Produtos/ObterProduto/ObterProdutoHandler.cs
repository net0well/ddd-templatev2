using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Produtos;
using IntegrationHub.Domain.Auditoria;
using Wolverine;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Queries.Produtos.ObterProduto;

public sealed class ObterProdutoHandler(ICrmProdutoPort crm, IMessageBus bus)
{
    [NonTransactional]
    public async Task<ProdutoDto> Handle(ObterProdutoRequest request, CancellationToken cancellationToken)
    {
        var registro = RegistrarAuditoriaRequest.Iniciar(
            AcaoAuditoria.Consultar, ObjetoAuditoria.Produto, request.Autor, AlvoAuditoriaDto.SoId(request.IdCrm));
        ProdutoDto produto;
        try
        {
            produto = await crm.ObterAsync(request.IdCrm, cancellationToken)
                ?? throw new NotFoundException("produtos.produto_nao_encontrado", "Produto não encontrado no Salesforce.");
        }
        catch (Exception)
        {
            // A consulta falhou: o registro fica como Falha, mesmo se quem chamou desistir da requisição.
            await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Falha }, CancellationToken.None);
            throw;
        }

        // A leitura terminou: o registro sai mesmo se quem chamou desistir da requisição.
        await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Sucesso }, CancellationToken.None);

        return produto;
    }
}
