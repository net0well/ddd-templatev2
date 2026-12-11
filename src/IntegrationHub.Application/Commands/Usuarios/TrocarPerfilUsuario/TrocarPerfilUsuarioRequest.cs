using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Usuarios;

namespace IntegrationHub.Application.Commands.Usuarios.TrocarPerfilUsuario;

public sealed record TrocarPerfilUsuarioRequest(string Id, PerfilUsuario Perfil, AutorDto Autor);
