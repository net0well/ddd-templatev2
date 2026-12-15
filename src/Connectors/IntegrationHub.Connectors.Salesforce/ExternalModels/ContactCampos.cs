using System.Text.Json.Serialization;

namespace IntegrationHub.Connectors.Salesforce.ExternalModels;

// Corpo do PATCH com o nome exato de cada campo na API; os nulos ficam fora do JSON.
public sealed record ContactCampos(
    [property: JsonPropertyName("Email")] string? Email,
    [property: JsonPropertyName("Phone")] string? Phone,
    [property: JsonPropertyName("Title")] string? Title);
