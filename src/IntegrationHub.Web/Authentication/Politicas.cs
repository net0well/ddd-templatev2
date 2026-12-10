namespace IntegrationHub.Web.Authentication;

public static class Politicas
{
    // Páginas: sem sessão vai ao login do Keycloak; sem o papel vai à página de acesso negado.
    public const string HubAdmin = "HubAdmin";

    // Chamadas da Api e do JSON do Swagger: 401 ou 403, sem redirecionar.
    public const string HubAdminApi = "HubAdminApi";

    public const string PapelHubAdmin = "hub.admin";
}
