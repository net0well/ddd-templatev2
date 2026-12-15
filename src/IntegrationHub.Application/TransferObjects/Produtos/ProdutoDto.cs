namespace IntegrationHub.Application.TransferObjects.Produtos;

public sealed record ProdutoDto(string IdCrm, string? Nome, string? Codigo, string? Familia, bool Ativo);
