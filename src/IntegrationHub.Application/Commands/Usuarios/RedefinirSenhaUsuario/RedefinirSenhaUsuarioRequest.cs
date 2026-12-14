using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Commands.Usuarios.RedefinirSenhaUsuario;

public sealed record RedefinirSenhaUsuarioRequest(string Id, AutorDto Autor);
