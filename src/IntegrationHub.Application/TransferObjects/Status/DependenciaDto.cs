using IntegrationHub.Application.Common.Status;

namespace IntegrationHub.Application.TransferObjects.Status;

public sealed record DependenciaDto(string Nome, SituacaoDependencia Situacao, long TempoDeRespostaEmMs);
