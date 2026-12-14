using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using Wolverine;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Commands.Usuarios.DesativarUsuario;

public sealed class DesativarUsuarioHandler(IUsuarioPort usuarios, IMessageBus bus)
{
    [NonTransactional]
    public async Task Handle(DesativarUsuarioRequest request, CancellationToken cancellationToken)
    {
        var registro = RegistrarAuditoriaRequest.Iniciar(AcaoAuditoria.Desativar, request.Autor, AlvoAuditoriaDto.SoId(request.Id));
        try
        {
            var alvo = await usuarios.ObterAsync(request.Id, cancellationToken)
                ?? throw new NotFoundException("usuarios.usuario_nao_encontrado", "Usuário não encontrado.");
            registro = registro with { Alvo = AlvoAuditoriaDto.Usuario(alvo) };
            TravaAcessoHelper.ConferirAdministradorKeycloak(alvo.AdministradorKeycloak);
            if (!alvo.Ativo)
                return;

            TravaAcessoHelper.ConferirRetirada(request.Autor.Id, alvo.Id, await usuarios.ListarAdministradoresAtivosAsync(cancellationToken));
            await usuarios.DesativarAsync(alvo.Id, cancellationToken);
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
