namespace IntegrationHub.Application.TransferObjects.Produtos;

public sealed record PrecoProdutoDto(string IdCrm, string? Catalogo, decimal PrecoUnitario, bool Ativo);
