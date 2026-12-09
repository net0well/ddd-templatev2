namespace IntegrationHub.Application.Common.Pagination;

public sealed record PagedResponse<T>(IReadOnlyList<T> Itens, int Pagina, int TamanhoPagina, bool TemProximaPagina)
{
    // Recebe até tamanhoPagina + 1 itens: o item a mais só indica que existe próxima página.
    public static PagedResponse<T> Criar(IReadOnlyList<T> itens, int pagina, int tamanhoPagina) =>
        new(itens.Take(tamanhoPagina).ToList(), pagina, tamanhoPagina, itens.Count > tamanhoPagina);
}
