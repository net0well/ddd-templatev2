using IntegrationHub.Application.Common.Logging;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Queries.Produtos.ListarProdutos;

public sealed record ListarProdutosRequest(string? Nome, bool? Ativo, AutorDto Autor, int Pagina = 1, int TamanhoPagina = 20)
{
    // O nome vem da query e chega ao log antes da validação: uma quebra nele não abre linha nova.
    public override string ToString() =>
        $"{nameof(ListarProdutosRequest)} {{ Nome = {LogHelper.UmaLinha(Nome)}, Ativo = {Ativo}, Autor = {Autor}, " +
        $"Pagina = {Pagina}, TamanhoPagina = {TamanhoPagina} }}";
}
