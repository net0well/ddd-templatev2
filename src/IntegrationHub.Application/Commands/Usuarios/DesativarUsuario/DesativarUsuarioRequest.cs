using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Commands.Usuarios.DesativarUsuario;

public sealed record DesativarUsuarioRequest(string Id, AutorDto Autor);
