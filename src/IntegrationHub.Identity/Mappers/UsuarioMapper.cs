using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Usuarios;
using IntegrationHub.Identity.ExternalModels;

namespace IntegrationHub.Identity.Mappers;

public static class UsuarioMapper
{
    public const string PapelAdministrador = "hub.admin";
    public const string PapelAnalista = "hub.analista";

    private const string TrocaSenha = "UPDATE_PASSWORD";

    public static UsuarioDto Converter(UserRepresentation usuario, IEnumerable<string> papeis, bool administradorKeycloak = false) =>
        new(
            usuario.Id ?? string.Empty,
            usuario.FirstName ?? string.Empty,
            usuario.LastName ?? string.Empty,
            usuario.Email ?? string.Empty,
            CalcularPerfil(papeis),
            usuario.Enabled == true,
            DateTimeOffset.FromUnixTimeMilliseconds(usuario.CreatedTimestamp ?? 0),
            usuario.RequiredActions?.Contains(TrocaSenha) == true,
            administradorKeycloak);

    // Os papéis diretos do realm dão o perfil. Qualquer papel efetivo do client realm-management (direto, por grupo ou por
    // papel composto) dá poder de administração no Keycloak.
    public static UsuarioDto Converter(
        UserRepresentation usuario, MappingsRepresentation papeis, IReadOnlyCollection<RoleRepresentation> papeisAdministracaoKeycloak) =>
        Converter(
            usuario,
            papeis.RealmMappings?.Select(papel => papel.Name).OfType<string>() ?? [],
            papeisAdministracaoKeycloak.Count > 0);

    public static UsuarioResumoDto ConverterResumo(UserRepresentation usuario, IEnumerable<string> papeis) =>
        new(
            usuario.Id ?? string.Empty,
            usuario.FirstName ?? string.Empty,
            usuario.LastName ?? string.Empty,
            usuario.Email ?? string.Empty,
            CalcularPerfil(papeis),
            usuario.Enabled == true);

    // Só o papel direto conta: hub.admin é Administrador mesmo com o hub.analista junto.
    public static PerfilUsuario CalcularPerfil(IEnumerable<string> papeis)
    {
        var nomes = papeis.ToHashSet(StringComparer.Ordinal);
        if (nomes.Contains(PapelAdministrador))
            return PerfilUsuario.Administrador;

        return nomes.Contains(PapelAnalista) ? PerfilUsuario.Analista : PerfilUsuario.SemPerfil;
    }

    public static string NomePapel(PerfilUsuario perfil) => perfil switch
    {
        PerfilUsuario.Administrador => PapelAdministrador,
        PerfilUsuario.Analista => PapelAnalista,
        _ => throw new ArgumentOutOfRangeException(nameof(perfil), perfil, "Só Administrador e Analista têm papel no realm.")
    };
}
