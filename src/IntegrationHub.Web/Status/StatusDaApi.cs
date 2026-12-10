namespace IntegrationHub.Web.Status;

// Cópia do JSON do GET /api/v1/status da Api.
public sealed record StatusDaApi(
    string Aplicacao,
    string Ambiente,
    string Versao,
    DateTimeOffset? DataDaVersao,
    IReadOnlyList<DependenciaDaApi> Dependencias,
    IReadOnlyList<string> Conectores);
