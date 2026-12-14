using IntegrationHub.Domain.Usuarios;

namespace IntegrationHub.Application.TransferObjects.Usuarios;

public sealed record UsuarioResumoDto(string Id, string Nome, string Sobrenome, string Email, PerfilUsuario Perfil, bool Ativo);
