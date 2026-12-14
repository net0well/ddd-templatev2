using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;

namespace IntegrationHub.Application.TransferObjects.Auditoria;

public sealed record RegistroAuditoriaDto(
    Guid Id,
    DateTimeOffset Quando,
    AcaoAuditoria Acao,
    ObjetoAuditoria Objeto,
    string AutorNome,
    string? AlvoId,
    string? AlvoNome,
    string? AlvoEmail,
    ResultadoAuditoria Resultado,
    IReadOnlyList<string> CamposAlterados,
    PerfilUsuario? Perfil,
    string? TraceId);
