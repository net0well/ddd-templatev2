using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using Wolverine;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Commands.Usuarios.ExcluirUsuario;

// O registro guarda o nome e o e-mail lidos antes: depois da exclusão, só ele diz quem foi excluído.
public sealed class ExcluirUsuarioHandler(IUsuarioPort usuarios, IMessageBus bus)
{
    [NonTransactional]
    public async Task Handle(ExcluirUsuarioRequest request, CancellationToken cancellationToken)
    {
        var registro = RegistrarAuditoriaRequest.Iniciar(AcaoAuditoria.Excluir, request.Autor, AlvoAuditoriaDto.SoId(request.Id));
        try
        {
            var alvo = await usuarios.ObterAsync(request.Id, cancellationToken)
                ?? throw new NotFoundException("usuarios.usuario_nao_encontrado", "Usuário não encontrado.");
            registro = registro with { Alvo = AlvoAuditoriaDto.Usuario(alvo) };

            TravaAcessoHelper.ConferirAdministradorKeycloak(alvo.AdministradorKeycloak);
            TravaAcessoHelper.ConferirRetirada(request.Autor.Id, alvo.Id, await usuarios.ListarAdministradoresAtivosAsync(cancellationToken));
            await usuarios.ExcluirAsync(alvo.Id, cancellationToken);
        }
        catch (Exception)
        {
            // A ação falhou: o registro fica como Falha, mesmo se quem chamou desistir da requisição.
            await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Falha }, CancellationToken.None);
            throw;
        }

        // O Keycloak já mudou: o registro sai mesmo se quem chamou desistir da requisição.
        await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Sucesso }, CancellationToken.None);
    }
}
