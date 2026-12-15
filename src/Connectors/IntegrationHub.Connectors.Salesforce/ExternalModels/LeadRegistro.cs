namespace IntegrationHub.Connectors.Salesforce.ExternalModels;

// A data vem como texto: o System.Text.Json não lê o offset +0000 do Salesforce.
public sealed record LeadRegistro(
    string Id,
    string? Name,
    string? Company,
    string? Email,
    string? Phone,
    string? Status,
    string? LeadSource,
    string? CreatedDate);
