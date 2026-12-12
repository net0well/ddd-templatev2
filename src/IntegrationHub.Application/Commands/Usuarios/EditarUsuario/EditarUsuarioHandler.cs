using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using Wolverine;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Commands.Usuarios.EditarUsuario;

public sealed class EditarUsuarioHandler(IUsuarioPort usuarios, IMessageBus bus)
{
    [NonTransactional]
    public async Task Handle(EditarUsuarioRequest request, CancellationToken cancellationToken)
    {
        var registro = RegistrarAuditoriaRequest.Iniciar(AcaoAuditoria.Editar, request.Autor, AlvoAuditoriaDto.SoId(request.Id));
        try
        {
            var alvo = await usuarios.ObterAsync(request.Id, cancellationToken)
                ?? throw new NotFoundException("usuarios.usuario_nao_encontrado", "Usuário não encontrado.");
            registro = registro with { Alvo = AlvoAuditoriaDto.Usuario(alvo), CamposAlterados = CamposAlterados(alvo, request) };
            TravaAcessoHelper.ConferirAdministradorKeycloak(alvo.AdministradorKeycloak);
            if (registro.CamposAlterados.Count == 0)
                return;

            await usuarios.EditarAsync(alvo.Id, request.Nome, request.Sobrenome, request.Email, cancellationToken);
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

    // Só os nomes dos campos, nunca os valores. O Keycloak guarda o e-mail em minúsculas: mudar só a caixa não muda nada.
    private static List<string> CamposAlterados(UsuarioDto alvo, EditarUsuarioRequest request)
    {
        var campos = new List<string>();
        if (!string.Equals(alvo.Nome, request.Nome, StringComparison.Ordinal))
            campos.Add("nome");
        if (!string.Equals(alvo.Sobrenome, request.Sobrenome, StringComparison.Ordinal))
            campos.Add("sobrenome");
        if (!string.Equals(alvo.Email, request.Email, StringComparison.OrdinalIgnoreCase))
            campos.Add("email");

        return campos;
    }
}
