namespace IntegrationHub.Connectors.Salesforce.ExternalModels;

public sealed record PricebookEntryRegistro(string Id, Pricebook2Registro? Pricebook2, decimal UnitPrice, bool IsActive);
