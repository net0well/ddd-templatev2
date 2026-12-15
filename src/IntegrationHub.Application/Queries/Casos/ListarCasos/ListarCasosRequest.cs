using IntegrationHub.Application.Common.Logging;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Queries.Casos.ListarCasos;

public sealed record ListarCasosRequest(string? ContaIdCrm, string? Status, AutorDto Autor, int Pagina = 1, int TamanhoPagina = 20)
{
    // Os filtros vêm da query e chegam ao log antes da validação: uma quebra neles não abre linha nova.
    public override string ToString() =>
        $"{nameof(ListarCasosRequest)} {{ ContaIdCrm = {LogHelper.UmaLinha(ContaIdCrm)}, Status = {LogHelper.UmaLinha(Status)}, " +
        $"Autor = {Autor}, Pagina = {Pagina}, TamanhoPagina = {TamanhoPagina} }}";
}
