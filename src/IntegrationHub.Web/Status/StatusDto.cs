namespace IntegrationHub.Web.Status;

// Cópia do JSON do GET /api/v1/status da Api.
public sealed record StatusDto(
    string Aplicacao,
    string Ambiente,
    string Versao,
    DateTimeOffset? DataDaVersao,
    IReadOnlyList<DependenciaDto> Dependencias,
    IReadOnlyList<string> Conectores);
