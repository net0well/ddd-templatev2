using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Commands.Usuarios.ExcluirUsuario;

public sealed record ExcluirUsuarioRequest(string Id, AutorDto Autor);
