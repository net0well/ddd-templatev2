using IntegrationHub.Domain.Auditoria;

namespace IntegrationHub.Application.TransferObjects.Auditoria;

// Período com De inclusive e Ate exclusive; Autor é o começo do nome de quem fez.
public sealed record FiltroAuditoriaDto(DateTimeOffset De, DateTimeOffset Ate, AcaoAuditoria? Acao, string? Autor);
