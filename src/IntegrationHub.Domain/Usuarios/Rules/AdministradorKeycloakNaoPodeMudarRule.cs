using IntegrationHub.SharedKernel.Rules;

namespace IntegrationHub.Domain.Usuarios.Rules;

// Quem administra o Keycloak só muda pelo console do Keycloak, fora das travas e da auditoria do hub.
public sealed class AdministradorKeycloakNaoPodeMudarRule(bool alvoEhAdministradorKeycloak) : IBusinessRule
{
    public string Code => "usuarios.administrador_keycloak";
    public string Message => "Não é possível alterar um administrador do Keycloak pelo hub.";
    public bool IsBroken() => alvoEhAdministradorKeycloak;
}
