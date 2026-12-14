namespace IntegrationHub.IntegrationTests.Api.Usuarios;

// Usuário do Keycloak falso, com os papéis diretos do realm e os do client realm-management (administração do Keycloak),
// diretos ou por grupo.
public sealed record UsuarioFalso(
    string Id,
    string Nome,
    string Sobrenome,
    string Email,
    string[] Papeis,
    bool Ativo = true,
    long CriadoEmMilissegundos = 1_765_411_200_000,
    string[]? AcoesPendentes = null,
    string[]? PapeisRealmManagement = null,
    string[]? PapeisRealmManagementPorGrupo = null)
{
    // Corpo no formato do UserRepresentation da Admin API.
    public object Representacao() => new
    {
        id = Id,
        firstName = Nome,
        lastName = Sobrenome,
        email = Email,
        enabled = Ativo,
        createdTimestamp = CriadoEmMilissegundos,
        requiredActions = AcoesPendentes ?? []
    };
}
