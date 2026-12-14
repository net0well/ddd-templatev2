using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;

namespace IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;

public sealed record RegistrarAuditoriaRequest(
    AcaoAuditoria Acao,
    ObjetoAuditoria Objeto,
    AutorDto Autor,
    AlvoAuditoriaDto Alvo,
    ResultadoAuditoria Resultado,
    IReadOnlyList<string> CamposAlterados,
    PerfilUsuario? Perfil)
{
    // Começa como Falha: o handler da ação marca Sucesso só depois que ela termina.
    public static RegistrarAuditoriaRequest Iniciar(AcaoAuditoria acao, AutorDto autor, AlvoAuditoriaDto alvo, PerfilUsuario? perfil = null) =>
        new(acao, ObjetoAuditoria.Usuario, autor, alvo, ResultadoAuditoria.Falha, [], perfil);
}
