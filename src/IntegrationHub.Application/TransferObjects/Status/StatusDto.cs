namespace IntegrationHub.Application.TransferObjects.Status;

public sealed record StatusDto(
    string Aplicacao,
    string Ambiente,
    string Versao,
    DateTimeOffset? DataDaVersao,
    IReadOnlyList<DependenciaDto> Dependencias,
    IReadOnlyList<string> Conectores);
