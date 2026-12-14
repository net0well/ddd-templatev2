namespace IntegrationHub.Identity.ExternalModels;

// Usuário da Admin API. Tudo opcional: o PUT parcial manda só o que muda.
public sealed record UserRepresentation
{
    public string? Id { get; init; }

    public string? Email { get; init; }

    public string? FirstName { get; init; }

    public string? LastName { get; init; }

    public bool? Enabled { get; init; }

    public bool? EmailVerified { get; init; }

    // Milissegundos desde 1970, em UTC.
    public long? CreatedTimestamp { get; init; }

    public IReadOnlyList<string>? RequiredActions { get; init; }

    public IReadOnlyList<CredentialRepresentation>? Credentials { get; init; }
}
