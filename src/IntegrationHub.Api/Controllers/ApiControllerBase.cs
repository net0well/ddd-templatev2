using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IntegrationHub.Api.Controllers;

// Base de todo controller versionado; a política de limite por-usuario já vale para toda rota.
[ApiController]
[Authorize]
public abstract class ApiControllerBase : ControllerBase
{
    protected string UsuarioId =>
        User.FindFirst("sub")?.Value ?? throw new InvalidOperationException("O token não tem o claim sub.");
}
