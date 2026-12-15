namespace IntegrationHub.Connectors.Salesforce.ExternalModels;

// Erro da REST API. O "message" pode repetir o SOQL ou o valor enviado: nunca vai para log nem exceção.
public sealed record ErroSalesforce(string? ErrorCode, string? Message);
