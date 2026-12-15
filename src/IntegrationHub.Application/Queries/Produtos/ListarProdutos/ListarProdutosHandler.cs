using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Pagination;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Produtos;
using IntegrationHub.Domain.Auditoria;
using Wolverine;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Queries.Produtos.ListarProdutos;

public sealed class ListarProdutosHandler(ICrmProdutoPort crm, IMessageBus bus)
{
    [NonTransactional]
    public async Task<PagedResponse<ProdutoDto>> Handle(ListarProdutosRequest request, CancellationToken cancellationToken)
    {
        // A lista não tem alvo, e o registro não guarda filtros nem a página.
        var registro = RegistrarAuditoriaRequest.Iniciar(
            AcaoAuditoria.Consultar, ObjetoAuditoria.Produto, request.Autor, new AlvoAuditoriaDto(null, null, null));
        PagedResponse<ProdutoDto> pagina;
        try
        {
            // Um produto a mais só indica que existe próxima página.
            var produtos = await crm.ListarAsync(
                request.Nome, request.Ativo, (request.Pagina - 1) * request.TamanhoPagina, request.TamanhoPagina + 1, cancellationToken);
            pagina = PagedResponse<ProdutoDto>.Criar(produtos, request.Pagina, request.TamanhoPagina);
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
