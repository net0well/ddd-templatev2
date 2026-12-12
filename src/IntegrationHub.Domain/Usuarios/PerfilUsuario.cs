namespace IntegrationHub.Domain.Usuarios;

// Administrador tem o hub.admin (que inclui o hub.analista); Analista, só o hub.analista.
public enum PerfilUsuario
{
    SemPerfil,
    Analista,
    Administrador
}
