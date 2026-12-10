namespace IntegrationHub.Web.Authentication;

// Endereço do logout do Keycloak, para onde o app leva o navegador depois de sair do Web.
public sealed record LogoutDto(string Url);
