using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Queries.Leads.ListarLeads;

public sealed record ListarLeadsRequest(string? Nome, string? Status, AutorDto Autor, int Pagina = 1, int TamanhoPagina = 20)
{
    // O filtro de nome é dado pessoal: fica fora do log que o Wolverine escreve quando a consulta falha.
    public override string ToString() =>
        $"{nameof(ListarLeadsRequest)} {{ Status = {Status}, Pagina = {Pagina}, TamanhoPagina = {TamanhoPagina}, Autor = {Autor} }}";
}
