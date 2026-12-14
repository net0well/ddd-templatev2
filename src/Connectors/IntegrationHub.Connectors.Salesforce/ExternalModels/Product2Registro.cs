namespace IntegrationHub.Connectors.Salesforce.ExternalModels;

// Na consulta de preços só vêm o Id e a subconsulta; PricebookEntries vem null quando nenhuma entrada atende ao filtro.
public sealed record Product2Registro(
    string Id,
    string? Name,
    string? ProductCode,
    string? Family,
    bool IsActive,
    RespostaConsulta<PricebookEntryRegistro>? PricebookEntries = null);
