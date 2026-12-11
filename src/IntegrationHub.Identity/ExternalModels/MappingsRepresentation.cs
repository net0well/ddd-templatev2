namespace IntegrationHub.Identity.ExternalModels;

// Papéis diretos do usuário: os do realm e, por clientId, os de cada client.
public sealed record MappingsRepresentation(
    IReadOnlyList<RoleRepresentation>? RealmMappings,
    IReadOnlyDictionary<string, ClientMappingsRepresentation>? ClientMappings);
