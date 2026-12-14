using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Queries.Produtos.ListarPrecosProduto;

public sealed record ListarPrecosProdutoRequest(string IdCrm, AutorDto Autor);
