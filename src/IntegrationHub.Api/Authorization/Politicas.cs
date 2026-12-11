namespace IntegrationHub.Api.Authorization;

// Cada policy exige o papel do Keycloak de mesmo nome; o hub.admin inclui o hub.analista no token.
public static class Politicas
{
    public const string HubAnalista = "hub.analista";
    public const string HubAdmin = "hub.admin";
}
