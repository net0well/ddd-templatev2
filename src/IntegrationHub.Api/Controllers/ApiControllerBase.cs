using IntegrationHub.Application.TransferObjects.Auditoria;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IntegrationHub.Api.Controllers;

// Base de todo controller versionado; a política de limite por-usuario já vale para toda rota.
// Os erros comuns ficam declarados aqui uma vez, para o Swagger de cada action.
[ApiController]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest, TipoDoProblema)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, TipoDoProblema)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, TipoDoProblema)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, TipoDoProblema)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, TipoDoProblema)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, TipoDoProblema)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests, TipoDoProblema)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, TipoDoProblema)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable, TipoDoProblema)]
public abstract class ApiControllerBase : ControllerBase
{
    private const string TipoDoProblema = "application/problem+json";

    protected string UsuarioId =>
        User.FindFirst("sub")?.Value ?? throw new InvalidOperationException("O token não tem o claim sub.");

    // Quem faz a ação: o sub e o nome completo do token (claim name); sem ele, o login (preferred_username).
    protected AutorDto Autor => new(UsuarioId, User.FindFirst("name")?.Value ?? User.Identity?.Name ?? UsuarioId);

    // Filtro de texto da query string, aparado; vazio ou só com espaços conta como não informado.
    protected static string? Filtro(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
