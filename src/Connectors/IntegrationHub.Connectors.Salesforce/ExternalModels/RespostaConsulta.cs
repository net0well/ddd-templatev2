namespace IntegrationHub.Connectors.Salesforce.ExternalModels;

public sealed record RespostaConsulta<T>(int TotalSize, bool Done, IReadOnlyList<T> Records);
