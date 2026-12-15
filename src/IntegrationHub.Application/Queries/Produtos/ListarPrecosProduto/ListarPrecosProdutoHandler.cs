using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Produtos;
using IntegrationHub.Domain.Auditoria;
using Wolverine;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Queries.Produtos.ListarPrecosProduto;

public sealed class ListarPrecosProdutoHandler(ICrmProdutoPort crm, IMessageBus bus)
{
    [NonTransactional]
    public async Task<PrecosProdutoDto> Handle(ListarPrecosProdutoRequest request, CancellationToken cancellationToken)
    {
        // O alvo é o produto dono dos preços.
        var registro = RegistrarAuditoriaRequest.Iniciar(
            AcaoAuditoria.Consultar, ObjetoAuditoria.PrecoProduto, request.Autor, AlvoAuditoriaDto.SoId(request.IdCrm));
        IReadOnlyList<PrecoProdutoDto> precos;
        try
        {
            // Vazio quando o produto existe sem preço ativo; nulo quando o produto não existe.
            precos = await crm.ListarPrecosAsync(request.IdCrm, cancellationToken)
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

        return new PrecosProdutoDto(precos);
    }
}
