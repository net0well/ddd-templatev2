using System.Text.Json.Serialization;

namespace IntegrationHub.Connectors.Salesforce.ExternalModels;

// Corpo do PATCH com o nome exato de cada campo na API; os nulos ficam fora do JSON. O valor sai como número e a data
// de fechamento como yyyy-MM-dd.
public sealed record OpportunityCampos(
    [property: JsonPropertyName("StageName")] string? StageName,
    [property: JsonPropertyName("Amount")] decimal? Amount,
    [property: JsonPropertyName("CloseDate")] DateOnly? CloseDate);
