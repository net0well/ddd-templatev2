using Asp.Versioning;
using IntegrationHub.Api.Authorization;
using IntegrationHub.Application.Commands.Usuarios.CriarUsuario;
using IntegrationHub.Application.Commands.Usuarios.DesativarUsuario;
using IntegrationHub.Application.Commands.Usuarios.EditarUsuario;
using IntegrationHub.Application.Commands.Usuarios.ExcluirUsuario;
using IntegrationHub.Application.Commands.Usuarios.ReativarUsuario;
using IntegrationHub.Application.Commands.Usuarios.RedefinirSenhaUsuario;
using IntegrationHub.Application.Commands.Usuarios.TrocarPerfilUsuario;
using IntegrationHub.Application.Common.Pagination;
using IntegrationHub.Application.Queries.Usuarios.ListarUsuarios;
using IntegrationHub.Application.Queries.Usuarios.ObterUsuario;
using IntegrationHub.Application.TransferObjects.Usuarios;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace IntegrationHub.Api.Controllers.v1;

// Dados pessoais e a senha temporária nunca ficam em cache. O id que não é GUID nem chega à ação: 404.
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

    [HttpGet("{id:guid}")]
    [EndpointSummary("Mostra um usuário do Keycloak")]
    [ProducesResponseType<UsuarioDto>(StatusCodes.Status200OK)]
    public Task<UsuarioDto> Obter(string id, CancellationToken cancellationToken) =>
        bus.InvokeAsync<UsuarioDto>(new ObterUsuarioRequest(id), cancellationToken);

    [HttpPost]
    [EndpointSummary("Cria o usuário no Keycloak com o perfil escolhido e devolve a senha temporária, uma única vez")]
    [ProducesResponseType<UsuarioCriadoDto>(StatusCodes.Status201Created)]
    public async Task<CreatedResult> Criar(NovoUsuarioDto dto, CancellationToken cancellationToken)
    {
        var criado = await bus.InvokeAsync<UsuarioCriadoDto>(
            new CriarUsuarioRequest(dto.Nome.Trim(), dto.Sobrenome.Trim(), dto.Email.Trim(), dto.Perfil, Autor), cancellationToken);

        // Relativo: o endereço interno da Api não chega ao navegador pelo Bff.
        return Created($"/api/v1/usuarios/{criado.Id}", criado);
    }

    [HttpPut("{id:guid}")]
    [EndpointSummary("Edita o nome, o sobrenome e o e-mail (que é o login) do usuário no Keycloak")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> Editar(string id, DadosUsuarioDto dto, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new EditarUsuarioRequest(id, dto.Nome.Trim(), dto.Sobrenome.Trim(), dto.Email.Trim(), Autor), cancellationToken);

        return NoContent();
    }

    [HttpPut("{id:guid}/perfil")]
    [EndpointSummary("Troca o perfil do usuário no Keycloak e encerra as sessões dele")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> TrocarPerfil(string id, NovoPerfilDto dto, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new TrocarPerfilUsuarioRequest(id, dto.Perfil, Autor), cancellationToken);

        return NoContent();
    }

    [HttpPost("{id:guid}/desativacoes")]
    [EndpointSummary("Desativa o usuário no Keycloak e encerra as sessões dele")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> Desativar(string id, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new DesativarUsuarioRequest(id, Autor), cancellationToken);

        return NoContent();
    }

    [HttpPost("{id:guid}/reativacoes")]
    [EndpointSummary("Reativa o usuário no Keycloak, com o mesmo perfil e a mesma senha")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> Reativar(string id, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new ReativarUsuarioRequest(id, Autor), cancellationToken);

        return NoContent();
    }

    [HttpPost("{id:guid}/senhas-temporarias")]
    [EndpointSummary("Grava uma senha temporária nova no Keycloak, encerra as sessões e devolve a senha, uma única vez")]
    [ProducesResponseType<SenhaTemporariaDto>(StatusCodes.Status200OK)]
    public Task<SenhaTemporariaDto> RedefinirSenha(string id, CancellationToken cancellationToken) =>
        bus.InvokeAsync<SenhaTemporariaDto>(new RedefinirSenhaUsuarioRequest(id, Autor), cancellationToken);

    [HttpDelete("{id:guid}")]
    [EndpointSummary("Exclui o usuário do Keycloak; a auditoria guarda o nome e o e-mail dele")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<NoContentResult> Excluir(string id, CancellationToken cancellationToken)
    {
        await bus.InvokeAsync(new ExcluirUsuarioRequest(id, Autor), cancellationToken);

        return NoContent();
    }
}
