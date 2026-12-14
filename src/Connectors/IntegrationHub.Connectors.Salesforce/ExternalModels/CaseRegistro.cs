namespace IntegrationHub.Connectors.Salesforce.ExternalModels;

// As datas vêm como texto: o System.Text.Json não lê o offset +0000 do Salesforce.
public sealed record CaseRegistro(
    string Id,
    string? CaseNumber,
    string? Subject,
    string? Status,
    string? Priority,
    string? Origin,
    string? AccountId,
    string? CreatedDate,
    string? ClosedDate);
