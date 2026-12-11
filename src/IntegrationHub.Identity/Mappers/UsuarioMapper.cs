using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Usuarios;
using IntegrationHub.Identity.ExternalModels;

namespace IntegrationHub.Identity.Mappers;

public static class UsuarioMapper
{
    public const string PapelAdministrador = "hub.admin";
    public const string PapelAnalista = "hub.analista";

    private const string ClientAdministracaoKeycloak = "realm-management";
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

    public static UsuarioDto Converter(UserRepresentation usuario, MappingsRepresentation papeis) =>
        Converter(
            usuario,
            papeis.RealmMappings?.Select(papel => papel.Name).OfType<string>() ?? [],
            EhAdministradorKeycloak(papeis));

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

    // Qualquer papel direto do client realm-management dá poder de administração no Keycloak.
    private static bool EhAdministradorKeycloak(MappingsRepresentation papeis) =>
        papeis.ClientMappings?.Values.Any(client =>
            client.Client == ClientAdministracaoKeycloak && client.Mappings is { Count: > 0 }) == true;

    public static string NomePapel(PerfilUsuario perfil) => perfil switch
    {
        PerfilUsuario.Administrador => PapelAdministrador,
        PerfilUsuario.Analista => PapelAnalista,
        _ => throw new ArgumentOutOfRangeException(nameof(perfil), perfil, "Só Administrador e Analista têm papel no realm.")
    };
}
