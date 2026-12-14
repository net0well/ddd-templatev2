using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Queries.Produtos.ListarProdutos;

public sealed record ListarProdutosRequest(string? Nome, bool? Ativo, AutorDto Autor, int Pagina = 1, int TamanhoPagina = 20);
