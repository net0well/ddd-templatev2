using IntegrationHub.Domain.Usuarios;

namespace IntegrationHub.Application.TransferObjects.Usuarios;

public sealed record UsuarioDto(
    string Id,
    string Nome,
    string Sobrenome,
    string Email,
    PerfilUsuario Perfil,
    bool Ativo,
    DateTimeOffset CriadoEm,
    bool TrocaSenhaPendente,
    bool AdministradorKeycloak = false);
