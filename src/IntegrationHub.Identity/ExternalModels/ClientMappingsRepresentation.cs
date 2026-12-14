namespace IntegrationHub.Identity.ExternalModels;

public sealed record ClientMappingsRepresentation(string? Id, string? Client, IReadOnlyList<RoleRepresentation>? Mappings);
