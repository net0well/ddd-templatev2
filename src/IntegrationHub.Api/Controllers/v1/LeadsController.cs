using Asp.Versioning;
using IntegrationHub.Api.Authorization;
using IntegrationHub.Application.Common.Pagination;
using IntegrationHub.Application.Queries.Leads.ListarLeads;
using IntegrationHub.Application.Queries.Leads.ObterLead;
using IntegrationHub.Application.TransferObjects.Leads;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;

namespace IntegrationHub.Api.Controllers.v1;

// Cada chamada gasta a cota do Salesforce, e os leads trazem dados pessoais, que nunca ficam em cache. O idCrm inválido
// chega ao validator, que responde 400 sem chamar o Salesforce.
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/leads")]
[Authorize(Policy = Politicas.HubAnalista)]
[EnableRateLimiting(RateLimitPolicies.Salesforce)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LeadsController(IMessageBus bus) : ApiControllerBase
{
    [HttpGet]
    [EndpointSummary("Lista os leads direto do Salesforce, em ordem de nome, com busca pelo começo do nome e pelo status")]
    [ProducesResponseType<PagedResponse<LeadDto>>(StatusCodes.Status200OK)]
    public Task<PagedResponse<LeadDto>> Listar(
        string? nome, string? status, int pagina = 1, int tamanhoPagina = 20, CancellationToken cancellationToken = default) =>
        bus.InvokeAsync<PagedResponse<LeadDto>>(
            new ListarLeadsRequest(Filtro(nome), Filtro(status), Autor, pagina, tamanhoPagina), cancellationToken);

    [HttpGet("{idCrm}")]
    [EndpointSummary("Mostra um lead direto do Salesforce")]
    [ProducesResponseType<LeadDto>(StatusCodes.Status200OK)]
    public Task<LeadDto> Obter(string idCrm, CancellationToken cancellationToken) =>
        bus.InvokeAsync<LeadDto>(new ObterLeadRequest(idCrm, Autor), cancellationToken);
}
