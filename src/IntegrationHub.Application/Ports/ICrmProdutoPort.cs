using IntegrationHub.Application.TransferObjects.Produtos;

namespace IntegrationHub.Application.Ports;

public interface ICrmProdutoPort
{
    // Em ordem de nome, com desempate pelo id; nome vazio ou só com espaços e ativo nulo não filtram.
    Task<IReadOnlyList<ProdutoDto>> ListarAsync(string? nome, bool? ativo, int pular, int quantidade, CancellationToken cancellationToken);

    // Ativo ou inativo; nulo quando o produto não existe ou o id é de outro objeto.
    Task<ProdutoDto?> ObterAsync(string idCrm, CancellationToken cancellationToken);

    // Só entradas ativas de catálogos ativos, em ordem do catálogo. Nulo quando o produto não existe; vazio quando existe
    // sem preço ativo em catálogo ativo.
    Task<IReadOnlyList<PrecoProdutoDto>?> ListarPrecosAsync(string produtoIdCrm, CancellationToken cancellationToken);
}
