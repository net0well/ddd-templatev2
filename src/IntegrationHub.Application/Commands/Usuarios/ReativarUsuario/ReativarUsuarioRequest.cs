using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Commands.Usuarios.ReativarUsuario;

public sealed record ReativarUsuarioRequest(string Id, AutorDto Autor);
