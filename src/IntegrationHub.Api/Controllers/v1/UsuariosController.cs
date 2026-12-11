using Asp.Versioning;
using IntegrationHub.Api.Authorization;
using IntegrationHub.Application.Common.Pagination;
using IntegrationHub.Application.Queries.Usuarios.ListarUsuarios;
using IntegrationHub.Application.Queries.Usuarios.ObterUsuario;
using IntegrationHub.Application.TransferObjects.Usuarios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace IntegrationHub.Api.Controllers.v1;

// Dados pessoais e a senha temporária nunca ficam em cache.
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/usuarios")]
[Authorize(Policy = Politicas.HubAdmin)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class UsuariosController(IMessageBus bus) : ApiControllerBase
{
    [HttpGet]
    [EndpointSummary("Lista os usuários do Keycloak em ordem de nome, com busca no nome e no e-mail")]
    [ProducesResponseType<PagedResponse<UsuarioResumoDto>>(StatusCodes.Status200OK)]
    public Task<PagedResponse<UsuarioResumoDto>> Listar(
        string? busca, int pagina = 1, int tamanhoPagina = 20, CancellationToken cancellationToken = default) =>
        bus.InvokeAsync<PagedResponse<UsuarioResumoDto>>(new ListarUsuariosRequest(busca, pagina, tamanhoPagina), cancellationToken);

    [HttpGet("{id}")]
    [EndpointSummary("Mostra um usuário do Keycloak")]
    [ProducesResponseType<UsuarioDto>(StatusCodes.Status200OK)]
    public Task<UsuarioDto> Obter(string id, CancellationToken cancellationToken) =>
        bus.InvokeAsync<UsuarioDto>(new ObterUsuarioRequest(id), cancellationToken);
}
