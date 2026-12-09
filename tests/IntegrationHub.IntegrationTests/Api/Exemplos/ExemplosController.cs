using Asp.Versioning;
using IntegrationHub.Api.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;

namespace IntegrationHub.IntegrationTests.Api.Exemplos;

// Rotas só de teste, fora da API versionada.
[ApiController]
[ApiVersionNeutral]
[Route("teste")]
public sealed class ExemplosController(IMessageBus bus) : ControllerBase
{
    [HttpPost("validacao")]
    public async Task<IActionResult> Validar([FromBody] ValidarRegistrosRequest request, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpGet("erros/{erro}")]
    public async Task<IActionResult> LancarErro(ErroExemplo erro, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new LancarErroRequest(erro), cancellationToken);
        return NoContent();
    }

    [HttpGet("autenticado")]
    [Authorize]
    public IActionResult Autenticado() => Ok(User.Identity?.Name);

    [HttpGet("politicas/hub-admin")]
    [Authorize(Policy = Politicas.HubAdmin)]
    public IActionResult HubAdmin() => NoContent();

    [HttpGet("sem-politica")]
    public IActionResult SemPolitica() => NoContent();

    [HttpGet("salesforce")]
    [EnableRateLimiting(PoliticasDeLimite.Salesforce)]
    public IActionResult Salesforce() => NoContent();

    [HttpGet("json")]
    public RespostaExemplo Json() => new("Exemplo de resposta", ErroExemplo.RejeitadoPeloCrm, null);

    [HttpGet("requisicao")]
    public DadosDaRequisicaoExemplo Requisicao() =>
        new(Request.Scheme, HttpContext.Connection.RemoteIpAddress?.ToString());
}
