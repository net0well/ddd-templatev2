namespace IntegrationHub.Identity.ExternalModels;

// O Keycloak confere o id e o nome do papel ao dar e ao tirar.
public sealed record RoleRepresentation(string? Id, string? Name);
