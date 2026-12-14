using System.Text.Json.Serialization;

namespace IntegrationHub.Connectors.Salesforce.ExternalModels;

public sealed record TokenResposta([property: JsonPropertyName("access_token")] string? AccessToken);
