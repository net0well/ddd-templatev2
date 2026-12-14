using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using Wolverine;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Commands.Usuarios.TrocarPerfilUsuario;

public sealed class TrocarPerfilUsuarioHandler(IUsuarioPort usuarios, IMessageBus bus)
{
    [NonTransactional]
    public async Task Handle(TrocarPerfilUsuarioRequest request, CancellationToken cancellationToken)
    {
        var registro = RegistrarAuditoriaRequest.Iniciar(
            AcaoAuditoria.TrocarPerfil, request.Autor, AlvoAuditoriaDto.SoId(request.Id), request.Perfil);
        try
        {
            var alvo = await usuarios.ObterAsync(request.Id, cancellationToken)
                ?? throw new NotFoundException("usuarios.usuario_nao_encontrado", "Usuário não encontrado.");
            registro = registro with { Alvo = AlvoAuditoriaDto.Usuario(alvo) };
            TravaAcessoHelper.ConferirAdministradorKeycloak(alvo.AdministradorKeycloak);
            if (alvo.Perfil == request.Perfil)
                return;

            // Só o perfil Administrador mantém o hub.admin: qualquer outro pode tirar o próprio acesso ou o do último admin.
            if (request.Perfil != PerfilUsuario.Administrador)
                TravaAcessoHelper.ConferirRetirada(request.Autor.Id, alvo.Id, await usuarios.ListarAdministradoresAtivosAsync(cancellationToken));

            await usuarios.TrocarPerfilAsync(alvo.Id, request.Perfil, cancellationToken);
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
