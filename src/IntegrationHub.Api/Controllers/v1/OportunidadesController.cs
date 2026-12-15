using Asp.Versioning;
using IntegrationHub.Api.Authorization;
using IntegrationHub.Application.Commands.Oportunidades.AtualizarOportunidade;
using IntegrationHub.Application.TransferObjects.Oportunidades;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;

namespace IntegrationHub.Api.Controllers.v1;

// Cada atualização gasta a cota do Salesforce. O idCrm inválido chega ao validator, que responde 400 sem chamar o
// Salesforce; o texto aparado que ficar vazio também. O valor vem como número e a data de fechamento em yyyy-MM-dd: outro
// formato não passa da leitura do corpo.
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/oportunidades")]
[Authorize(Policy = Politicas.HubAdmin)]
[EnableRateLimiting(RateLimitPolicies.Salesforce)]
public sealed class OportunidadesController(IMessageBus bus) : ApiControllerBase
{
    [HttpPatch("{idCrm}")]
    [EndpointSummary("Atualiza os campos informados da oportunidade, com a resposta direto do Salesforce")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> Atualizar(string idCrm, CamposOportunidadeDto campos, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(
            new AtualizarOportunidadeRequest(idCrm, campos.Etapa?.Trim(), campos.Valor, campos.DataFechamento, Autor),
            cancellationToken);

        return NoContent();
    }
}
