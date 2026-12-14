using System.Diagnostics;
using IntegrationHub.Domain.Auditoria;

namespace IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;

// Com transação própria: o Wolverine grava o registro ao terminar, separado da ação que ele descreve.
public sealed class RegistrarAuditoriaHandler(IRegistroAuditoriaRepository registros, TimeProvider relogio)
{
    public void Handle(RegistrarAuditoriaRequest request) =>
        registros.Adicionar(RegistroAuditoria.Registrar(
            request.Acao,
            request.Objeto,
            request.Autor.Id,
            request.Autor.Nome,
            request.Alvo.Id,
            request.Alvo.Nome,
            request.Alvo.Email,
            request.Resultado,
            request.CamposAlterados,
            request.Perfil,
            Activity.Current?.TraceId.ToHexString(),
            relogio.GetUtcNow()));
}
