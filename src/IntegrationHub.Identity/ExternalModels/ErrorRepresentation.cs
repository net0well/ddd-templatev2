namespace IntegrationHub.Identity.ExternalModels;

// Erro da Admin API. Os params podem trazer o valor recusado: ficam fora do modelo e do log.
public sealed record ErrorRepresentation(string? ErrorMessage, IReadOnlyList<ErrorRepresentation>? Errors);
