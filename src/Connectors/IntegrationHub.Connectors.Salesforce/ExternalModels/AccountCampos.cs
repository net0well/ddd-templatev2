using System.Text.Json.Serialization;

namespace IntegrationHub.Connectors.Salesforce.ExternalModels;

// Corpo do PATCH com o nome exato de cada campo na API; os nulos ficam fora do JSON.
public sealed record AccountCampos(
    [property: JsonPropertyName("Name")] string? Name,
    [property: JsonPropertyName("Phone")] string? Phone,
    [property: JsonPropertyName("Website")] string? Website,
    [property: JsonPropertyName("Industry")] string? Industry);
