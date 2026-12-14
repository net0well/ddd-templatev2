using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Usuarios;

namespace IntegrationHub.Application.Ports;

public interface IUsuarioPort
{
    // Todos os que casam com a busca, até o máximo configurado, sem ordem; o perfil já calculado.
    Task<IReadOnlyList<UsuarioResumoDto>> ListarAsync(string? busca, CancellationToken cancellationToken);

    Task<UsuarioDto?> ObterAsync(string id, CancellationToken cancellationToken);

    Task<UsuarioDto?> ObterPorEmailAsync(string email, CancellationToken cancellationToken);

    Task<IReadOnlyCollection<string>> ListarAdministradoresAtivosAsync(CancellationToken cancellationToken);

    // Cria ativo, com troca obrigatória da senha; PerfilAtribuido = false quando só a atribuição do perfil falhou.
    Task<ResultadoCriacaoUsuarioDto> CriarAsync(
        string email, string? nome, string? sobrenome, PerfilUsuario perfil, string senhaTemporaria, CancellationToken cancellationToken);

    Task EditarAsync(string id, string nome, string sobrenome, string email, CancellationToken cancellationToken);

    // Deixa só o perfil novo e encerra as sessões.
    Task TrocarPerfilAsync(string id, PerfilUsuario perfil, CancellationToken cancellationToken);

    // Desativa e encerra as sessões.
    Task DesativarAsync(string id, CancellationToken cancellationToken);

    Task ReativarAsync(string id, CancellationToken cancellationToken);

    // Grava a senha temporária com troca obrigatória e encerra as sessões.
    Task RedefinirSenhaAsync(string id, string senhaTemporaria, CancellationToken cancellationToken);

    Task ExcluirAsync(string id, CancellationToken cancellationToken);
}
