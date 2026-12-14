using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Queries.Produtos.ObterProduto;

public sealed record ObterProdutoRequest(string IdCrm, AutorDto Autor);
