namespace IntegrationHub.Application.TransferObjects.Produtos;

// Só o retorno do handler: o Wolverine trataria uma coleção solta como mensagens em cascata.
public sealed record PrecosProdutoDto(IReadOnlyList<PrecoProdutoDto> Itens);
