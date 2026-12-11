using System.Text.Json.Serialization;

namespace IntegrationHub.Identity.ExternalModels;

public sealed record TokenResposta([property: JsonPropertyName("access_token")] string? AccessToken);
