using Asp.Versioning;
using IntegrationHub.Api.Authorization;
using IntegrationHub.Application.Common.Pagination;
using IntegrationHub.Application.Queries.Auditoria.ListarRegistrosAuditoria;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Auditoria;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace IntegrationHub.Api.Controllers.v1;

// Os registros trazem nome e e-mail: nunca ficam em cache.
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/auditoria")]
[Authorize(Policy = Politicas.HubAdmin)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuditoriaController(IMessageBus bus) : ApiControllerBase
{
    [HttpGet]
    [EndpointSummary("Lista as ações auditadas da gestão de usuários e das consultas e atualizações no Salesforce, da mais recente à mais antiga; sem período, os últimos 7 dias")]
    [ProducesResponseType<PagedResponse<RegistroAuditoriaDto>>(StatusCodes.Status200OK)]
    public Task<PagedResponse<RegistroAuditoriaDto>> Listar(
        DateTimeOffset? de,
        DateTimeOffset? ate,
        AcaoAuditoria? acao,
        string? autor,
        int pagina = 1,
        int tamanhoPagina = 50,
        CancellationToken cancellationToken = default) =>
        bus.InvokeAsync<PagedResponse<RegistroAuditoriaDto>>(
            new ListarRegistrosAuditoriaRequest(de, ate, acao, autor, pagina, tamanhoPagina), cancellationToken);
}
