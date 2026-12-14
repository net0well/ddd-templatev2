using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Queries.Casos.ObterCaso;

public sealed record ObterCasoRequest(string IdCrm, AutorDto Autor);
