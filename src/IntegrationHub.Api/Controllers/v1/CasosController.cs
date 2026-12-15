using Asp.Versioning;
using IntegrationHub.Api.Authorization;
using IntegrationHub.Application.Common.Pagination;
using IntegrationHub.Application.Queries.Casos.ListarCasos;
using IntegrationHub.Application.Queries.Casos.ObterCaso;
using IntegrationHub.Application.TransferObjects.Casos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;

namespace IntegrationHub.Api.Controllers.v1;

// Cada chamada gasta a cota do Salesforce, e o assunto dos casos pode trazer dados pessoais, que nunca ficam em cache. O
// idCrm inválido chega ao validator, que responde 400 sem chamar o Salesforce.
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/casos")]
[Authorize(Policy = Politicas.HubAnalista)]
[EnableRateLimiting(RateLimitPolicies.Salesforce)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CasosController(IMessageBus bus) : ApiControllerBase
{
    [HttpGet]
    [EndpointSummary("Lista os casos direto do Salesforce, do mais recente ao mais antigo, com filtro pela conta e pelo status")]
    [ProducesResponseType<PagedResponse<CasoDto>>(StatusCodes.Status200OK)]
    public Task<PagedResponse<CasoDto>> Listar(
        string? contaIdCrm, string? status, int pagina = 1, int tamanhoPagina = 20, CancellationToken cancellationToken = default) =>
        bus.InvokeAsync<PagedResponse<CasoDto>>(
            new ListarCasosRequest(Filtro(contaIdCrm), Filtro(status), Autor, pagina, tamanhoPagina), cancellationToken);

    [HttpGet("{idCrm}")]
    [EndpointSummary("Mostra um caso direto do Salesforce")]
    [ProducesResponseType<CasoDto>(StatusCodes.Status200OK)]
    public Task<CasoDto> Obter(string idCrm, CancellationToken cancellationToken) =>
        bus.InvokeAsync<CasoDto>(new ObterCasoRequest(idCrm, Autor), cancellationToken);
}
