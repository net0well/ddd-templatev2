using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Options;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wolverine;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Commands.Usuarios.GarantirAdministradorInicial;

// Na subida, devolve o acesso ao administrador da configuração quando o realm não tem nenhum hub.admin ativo.
public sealed class GarantirAdministradorInicialHandler(
    IUsuarioPort usuarios,
    IMessageBus bus,
    IOptions<BootstrapOptions> opcoes,
    ILogger<GarantirAdministradorInicialHandler> logger)
{
    private static readonly AutorDto Sistema = new(null, "Sistema (subida)");

    [NonTransactional]
    public async Task Handle(GarantirAdministradorInicialRequest request, CancellationToken cancellationToken)
    {
        if ((await usuarios.ListarAdministradoresAtivosAsync(cancellationToken)).Count > 0)
            return;

        var email = opcoes.Value.EmailAdministrador;
        var senha = opcoes.Value.SenhaTemporaria;
        // O aviso leva só o nome da chave: os valores são dado pessoal e segredo.
        if (string.IsNullOrWhiteSpace(email))
            AvisarChaveVazia(nameof(BootstrapOptions.EmailAdministrador));
        if (string.IsNullOrWhiteSpace(senha))
            AvisarChaveVazia(nameof(BootstrapOptions.SenhaTemporaria));
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(senha))
            return;

        var existente = await usuarios.ObterPorEmailAsync(email, cancellationToken);
        if (existente is null)
        {
            await CriarAsync(email, senha, cancellationToken);
            return;
        }

        // A senha de quem já existe não muda: só volta o perfil e o acesso.
        var alvo = AlvoAuditoriaDto.Usuario(existente);
        if (existente.Perfil != PerfilUsuario.Administrador)
            await ExecutarAsync(RegistrarAuditoriaRequest.Iniciar(AcaoAuditoria.TrocarPerfil, Sistema, alvo, PerfilUsuario.Administrador),
                () => usuarios.TrocarPerfilAsync(existente.Id, PerfilUsuario.Administrador, cancellationToken));
        if (!existente.Ativo)
            await ExecutarAsync(RegistrarAuditoriaRequest.Iniciar(AcaoAuditoria.Reativar, Sistema, alvo),
                () => usuarios.ReativarAsync(existente.Id, cancellationToken));
    }

    private async Task CriarAsync(string email, string senha, CancellationToken cancellationToken)
    {
        var alvo = new AlvoAuditoriaDto(null, null, email);
        var registro = RegistrarAuditoriaRequest.Iniciar(AcaoAuditoria.Criar, Sistema, alvo, PerfilUsuario.Administrador);
        ResultadoCriacaoUsuarioDto criado;
        try
        {
            criado = await usuarios.CriarAsync(email, null, null, PerfilUsuario.Administrador, senha, cancellationToken);
        }
        catch (Exception)
        {
            // A ação falhou: o registro fica como Falha, mesmo se a subida for interrompida.
            await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Falha }, CancellationToken.None);
            throw;
        }

        registro = registro with { Alvo = alvo with { Id = criado.Id } };
        // O Keycloak já mudou: o registro sai mesmo se a subida for interrompida.
        await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Sucesso }, CancellationToken.None);
        // Criado sem o papel: a atribuição fica como troca de perfil que falhou, e a subida seguinte dá o perfil.
        if (!criado.PerfilAtribuido)
            await bus.InvokeAsync(registro with { Acao = AcaoAuditoria.TrocarPerfil, Resultado = ResultadoAuditoria.Falha }, CancellationToken.None);

        logger.LogInformation("Administrador inicial criado (id {UsuarioId}).", criado.Id);
    }

    private async Task ExecutarAsync(RegistrarAuditoriaRequest registro, Func<Task> acao)
    {
        try
        {
            await acao();
        }
        catch (Exception)
        {
            // A ação falhou: o registro fica como Falha, mesmo se a subida for interrompida.
            await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Falha }, CancellationToken.None);
            throw;
        }

        // O Keycloak já mudou: o registro sai mesmo se a subida for interrompida.
        await bus.InvokeAsync(registro with { Resultado = ResultadoAuditoria.Sucesso }, CancellationToken.None);
    }

    private void AvisarChaveVazia(string propriedade) =>
        logger.LogWarning("Nenhum hub.admin ativo e a configuração {Chave} está vazia: o administrador inicial não foi criado.",
            $"{BootstrapOptions.Secao}:{propriedade}");
}
