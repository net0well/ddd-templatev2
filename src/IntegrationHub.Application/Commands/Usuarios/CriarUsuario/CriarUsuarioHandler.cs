using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Auditoria;
using Wolverine;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Commands.Usuarios.CriarUsuario;

public sealed class CriarUsuarioHandler(IUsuarioPort usuarios, IMessageBus bus)
{
    [NonTransactional]
    public async Task<UsuarioCriadoDto> Handle(CriarUsuarioRequest request, CancellationToken cancellationToken)
    {
        // O alvo é o do pedido; o id só existe depois que o Keycloak cria o usuário.
        var alvo = new AlvoAuditoriaDto(null, $"{request.Nome} {request.Sobrenome}", request.Email);
        var registro = RegistrarAuditoriaRequest.Iniciar(AcaoAuditoria.Criar, request.Autor, alvo, request.Perfil);
        var senhaTemporaria = SenhaTemporariaHelper.Gerar();
        ResultadoCriacaoUsuarioDto criado;
        try
        {
            criado = await usuarios.CriarAsync(
                request.Email, request.Nome, request.Sobrenome, request.Perfil, senhaTemporaria, cancellationToken);
        }
        catch (Exception)
        {
            // A ação falhou: o registro fica como Falha, mesmo se quem chamou desistir da requisição.
            await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Falha }, CancellationToken.None);
            throw;
        }

        registro = registro with { Alvo = alvo with { Id = criado.Id } };
        // O Keycloak já mudou: o registro sai mesmo se quem chamou desistir da requisição.
        await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Sucesso }, CancellationToken.None);
        // Criado sem o papel: a atribuição do perfil fica registrada como uma troca de perfil que falhou.
        if (!criado.PerfilAtribuido)
            await bus.InvokeAsync(registro with { Acao = AcaoAuditoria.TrocarPerfil, Resultado = ResultadoAuditoria.Falha }, CancellationToken.None);

        return new UsuarioCriadoDto(criado.Id, senhaTemporaria, criado.PerfilAtribuido);
    }
}
