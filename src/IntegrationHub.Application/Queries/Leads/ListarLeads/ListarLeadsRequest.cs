using IntegrationHub.Application.Common.Logging;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Queries.Leads.ListarLeads;

public sealed record ListarLeadsRequest(string? Nome, string? Status, AutorDto Autor, int Pagina = 1, int TamanhoPagina = 20)
{
    // O filtro de nome é dado pessoal: fica fora do log que o Wolverine escreve quando a consulta falha. O status vem da
    // query e sai numa linha só.
    public override string ToString() =>
        $"{nameof(ListarLeadsRequest)} {{ Status = {LogHelper.UmaLinha(Status)}, Pagina = {Pagina}, TamanhoPagina = {TamanhoPagina}, " +
        $"Autor = {Autor} }}";
}
