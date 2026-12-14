using Asp.Versioning;
using IntegrationHub.Api.Authorization;
using IntegrationHub.Application.Commands.Contas.AtualizarConta;
using IntegrationHub.Application.TransferObjects.Contas;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;

namespace IntegrationHub.Api.Controllers.v1;

// Cada atualização gasta a cota do Salesforce. O idCrm inválido chega ao validator, que responde 400 sem chamar o
// Salesforce; o texto aparado que ficar vazio também.
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/contas")]
[Authorize(Policy = Politicas.HubAdmin)]
[EnableRateLimiting(RateLimitPolicies.Salesforce)]
public sealed class ContasController(IMessageBus bus) : ApiControllerBase
{
    [HttpPatch("{idCrm}")]
    [EndpointSummary("Atualiza os campos informados da conta, com a resposta direto do Salesforce")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> Atualizar(string idCrm, CamposContaDto campos, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(
            new AtualizarContaRequest(idCrm, campos.Nome?.Trim(), campos.Telefone?.Trim(), campos.Site?.Trim(), campos.Setor?.Trim(), Autor),
            cancellationToken);

        return NoContent();
    }
}
