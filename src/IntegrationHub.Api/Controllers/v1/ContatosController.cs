using Asp.Versioning;
using IntegrationHub.Api.Authorization;
using IntegrationHub.Application.Commands.Contatos.AtualizarContato;
using IntegrationHub.Application.TransferObjects.Contatos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;

namespace IntegrationHub.Api.Controllers.v1;

// Cada atualização gasta a cota do Salesforce. O idCrm inválido chega ao validator, que responde 400 sem chamar o
// Salesforce; o texto aparado que ficar vazio também.
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/contatos")]
[Authorize(Policy = Politicas.HubAdmin)]
[EnableRateLimiting(RateLimitPolicies.Salesforce)]
public sealed class ContatosController(IMessageBus bus) : ApiControllerBase
{
    [HttpPatch("{idCrm}")]
    [EndpointSummary("Atualiza os campos informados do contato, com a resposta direto do Salesforce")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> Atualizar(string idCrm, CamposContatoDto campos, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(
            new AtualizarContatoRequest(idCrm, campos.Email?.Trim(), campos.Telefone?.Trim(), campos.Cargo?.Trim(), Autor),
            cancellationToken);

        return NoContent();
    }
}
