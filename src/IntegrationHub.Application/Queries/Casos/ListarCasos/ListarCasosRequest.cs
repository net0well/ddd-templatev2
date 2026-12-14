using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Queries.Casos.ListarCasos;

public sealed record ListarCasosRequest(string? ContaIdCrm, string? Status, AutorDto Autor, int Pagina = 1, int TamanhoPagina = 20);
