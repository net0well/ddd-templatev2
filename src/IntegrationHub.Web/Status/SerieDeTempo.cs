namespace IntegrationHub.Web.Status;

// Um tempo por verificação em que a Api respondeu; nulo quando a dependência não veio naquela verificação.
public sealed record SerieDeTempo(string Dependencia, IReadOnlyList<long?> TemposEmMs);
