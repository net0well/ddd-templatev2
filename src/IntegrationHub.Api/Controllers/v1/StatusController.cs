using Asp.Versioning;
using IntegrationHub.Api.Authorization;
using IntegrationHub.Application.Queries.Status.ObterStatus;
using IntegrationHub.Application.TransferObjects.Status;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace IntegrationHub.Api.Controllers.v1;

[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/status")]
public sealed class StatusController(IMessageBus bus) : ApiControllerBase
{
    [HttpGet]
    [Authorize(Policy = Politicas.HubAnalista)]
    [EndpointSummary("Mostra a versão da aplicação e a situação das dependências")]
    [ProducesResponseType<StatusDto>(StatusCodes.Status200OK)]
    public Task<StatusDto> Obter(CancellationToken cancellationToken) =>
        bus.InvokeAsync<StatusDto>(new ObterStatusRequest(), cancellationToken);
}
