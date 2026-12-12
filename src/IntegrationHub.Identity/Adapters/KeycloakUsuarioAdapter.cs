using System.Net;
using System.Net.Http.Json;
using FluentValidation;
using FluentValidation.Results;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Usuarios;
using IntegrationHub.Identity.ExternalModels;
using IntegrationHub.Identity.Http;
using IntegrationHub.Identity.Mappers;
using IntegrationHub.Identity.Options;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Identity.Adapters;

// Só lê e mexe nos papéis hub.admin e hub.analista. Os logs levam só o id do usuário e o status, nunca nome, e-mail ou termo.
public sealed class KeycloakUsuarioAdapter(
    KeycloakAdminClient keycloak,
    HybridCache cache,
    IOptions<KeycloakOptions> opcoes,
    ILogger<KeycloakUsuarioAdapter> logger) : IUsuarioPort, IInjectScoped
{
    private const int TamanhoPagina = 100;
    private const string CodigoNaoEncontrado = "usuarios.usuario_nao_encontrado";
    private const string DadosRecusados = "O Keycloak recusou os dados do usuário.";
    private const string ClientAdministracaoKeycloak = "realm-management";
    private const string ChaveClientAdministracao = "keycloak:realm-management:id";

    // O id do client não muda enquanto o realm existir.
    private static readonly HybridCacheEntryOptions OpcoesCacheClientAdministracao = new()
    {
        Expiration = TimeSpan.FromHours(1),
        LocalCacheExpiration = TimeSpan.FromHours(1)
    };

    public async Task<IReadOnlyList<UsuarioResumoDto>> ListarAsync(string? busca, CancellationToken cancellationToken)
    {
        // * e " têm sentido especial na busca do Keycloak; *termo* procura o trecho em qualquer posição.
        var termo = busca?.Replace("*", string.Empty).Replace("\"", string.Empty).Trim();
        var filtro = string.IsNullOrEmpty(termo) ? string.Empty : $"&search={Uri.EscapeDataString($"*{termo}*")}";

        var (usuarios, chegouAoMaximo) = await LerPaginasAsync("users", filtro, cancellationToken);
        if (chegouAoMaximo)
            logger.LogWarning("A lista de usuários parou no máximo configurado, com {Total} usuários lidos.", usuarios.Count);
        if (usuarios.Count == 0)
            return [];

        var administradores = await IdsComOPapelAsync(UsuarioMapper.PapelAdministrador, cancellationToken);
        var analistas = await IdsComOPapelAsync(UsuarioMapper.PapelAnalista, cancellationToken);

        return usuarios
            .Select(usuario => UsuarioMapper.ConverterResumo(usuario, PapeisPelosIds(usuario.Id, administradores, analistas)))
            .ToList();
    }

    public async Task<UsuarioDto?> ObterAsync(string id, CancellationToken cancellationToken)
    {
        var usuario = await LerAsync<UserRepresentation>($"users/{Uri.EscapeDataString(id)}", cancellationToken);

        return usuario is null ? null : await ConverterComPapeisAsync(usuario, cancellationToken);
    }

    public async Task<UsuarioDto?> ObterPorEmailAsync(string email, CancellationToken cancellationToken)
    {
        var encontrados = await LerAsync<List<UserRepresentation>>(
            $"users?email={Uri.EscapeDataString(email)}&exact=true", cancellationToken) ?? [];
        var usuario = encontrados.FirstOrDefault();

        return usuario is null ? null : await ConverterComPapeisAsync(usuario, cancellationToken);
    }

    public async Task<IReadOnlyCollection<string>> ListarAdministradoresAtivosAsync(CancellationToken cancellationToken)
    {
        var (administradores, _) = await LerPaginasAsync(
            $"roles/{Uri.EscapeDataString(UsuarioMapper.PapelAdministrador)}/users", string.Empty, cancellationToken);

        return administradores.Where(administrador => administrador.Enabled == true).Select(administrador => administrador.Id).OfType<string>().ToList();
    }

    public async Task<ResultadoCriacaoUsuarioDto> CriarAsync(
        string email, string? nome, string? sobrenome, PerfilUsuario perfil, string senhaTemporaria, CancellationToken cancellationToken)
    {
        var papel = UsuarioMapper.NomePapel(perfil);
        var novo = new UserRepresentation
        {
            Email = email,
            FirstName = nome,
            LastName = sobrenome,
            Enabled = true,
            EmailVerified = true,
            Credentials = [new CredentialRepresentation("password", senhaTemporaria, Temporary: true)]
        };

        string id;
        using (var resposta = await keycloak.EnviarAsync(HttpMethod.Post, "users", novo, cancellationToken))
        {
            await GarantirEscritaAsync(resposta, cancellationToken);
            id = IdCriado(resposta);
        }

        // O usuário já existe: o perfil é dado mesmo se quem chamou desistir, e a falha ao dar o perfil vira resultado,
        // para a senha não se perder.
        try
        {
            await AdicionarPapelAsync(id, papel, CancellationToken.None);
        }
        catch (Exception excecao)
        {
            logger.LogWarning("O usuário {Id} foi criado, mas o perfil não pôde ser atribuído ({Falha}).", id, excecao.GetType().Name);
            return new ResultadoCriacaoUsuarioDto(id, PerfilAtribuido: false);
        }

        return new ResultadoCriacaoUsuarioDto(id, PerfilAtribuido: true);
    }

    public Task EditarAsync(string id, string nome, string sobrenome, string email, CancellationToken cancellationToken) =>
        EscreverAsync(
            HttpMethod.Put, $"users/{Uri.EscapeDataString(id)}",
            new UserRepresentation { FirstName = nome, LastName = sobrenome, Email = email }, cancellationToken);

    // O papel novo entra antes de o antigo sair: uma falha no meio deixa os dois (Administrador), nunca nenhum. Com o
    // papel novo dado, o resto vai até o fim mesmo se quem chamou desistir.
    public async Task TrocarPerfilAsync(string id, PerfilUsuario perfil, CancellationToken cancellationToken)
    {
        var novo = await LerPapelAsync(UsuarioMapper.NomePapel(perfil), cancellationToken);
        var antigo = await LerPapelAsync(
            perfil == PerfilUsuario.Administrador ? UsuarioMapper.PapelAnalista : UsuarioMapper.PapelAdministrador, cancellationToken);

        await EscreverAsync(HttpMethod.Post, $"users/{Uri.EscapeDataString(id)}/role-mappings/realm", new[] { novo }, cancellationToken);
        await EscreverAsync(HttpMethod.Delete, $"users/{Uri.EscapeDataString(id)}/role-mappings/realm", new[] { antigo }, CancellationToken.None);
        await EncerrarSessoesAsync(id);
    }

    public async Task DesativarAsync(string id, CancellationToken cancellationToken)
    {
        await EscreverAsync(HttpMethod.Put, $"users/{Uri.EscapeDataString(id)}", new UserRepresentation { Enabled = false }, cancellationToken);
        await EncerrarSessoesAsync(id);
    }

    public Task ReativarAsync(string id, CancellationToken cancellationToken) =>
        EscreverAsync(HttpMethod.Put, $"users/{Uri.EscapeDataString(id)}", new UserRepresentation { Enabled = true }, cancellationToken);

    public async Task RedefinirSenhaAsync(string id, string senhaTemporaria, CancellationToken cancellationToken)
    {
        await EscreverAsync(
            HttpMethod.Put, $"users/{Uri.EscapeDataString(id)}/reset-password",
            new CredentialRepresentation("password", senhaTemporaria, Temporary: true), cancellationToken);
        await EncerrarSessoesAsync(id);
    }

    // O Keycloak encerra as sessões do usuário excluído junto.
    public Task ExcluirAsync(string id, CancellationToken cancellationToken) =>
        EscreverAsync(HttpMethod.Delete, $"users/{Uri.EscapeDataString(id)}", null, cancellationToken);

    // Páginas de 100 até vir uma incompleta ou chegar ao máximo configurado.
    private async Task<(List<UserRepresentation> Usuarios, bool ChegouAoMaximo)> LerPaginasAsync(
        string caminho, string filtro, CancellationToken cancellationToken)
    {
        var maximo = opcoes.Value.MaximoUsuarios;
        var lidos = new List<UserRepresentation>();
        while (lidos.Count < maximo)
        {
            var tamanho = Math.Min(TamanhoPagina, maximo - lidos.Count);
            var pagina = await LerAsync<List<UserRepresentation>>(
                $"{caminho}?first={lidos.Count}&max={tamanho}{filtro}", cancellationToken) ?? [];
            lidos.AddRange(pagina);
            if (pagina.Count < tamanho)
                return (lidos, false);
        }

        return (lidos, true);
    }

    private async Task<HashSet<string>> IdsComOPapelAsync(string papel, CancellationToken cancellationToken)
    {
        var (usuarios, _) = await LerPaginasAsync($"roles/{Uri.EscapeDataString(papel)}/users", string.Empty, cancellationToken);

        return usuarios.Select(usuario => usuario.Id).OfType<string>().ToHashSet(StringComparer.Ordinal);
    }

    private static List<string> PapeisPelosIds(string? id, HashSet<string> administradores, HashSet<string> analistas)
    {
        var papeis = new List<string>();
        if (id is not null && administradores.Contains(id))
            papeis.Add(UsuarioMapper.PapelAdministrador);
        if (id is not null && analistas.Contains(id))
            papeis.Add(UsuarioMapper.PapelAnalista);

        return papeis;
    }

    // Os papéis diretos do realm dão o perfil; os efetivos do realm-management (diretos, por grupo ou por papel composto)
    // dizem se o usuário administra o Keycloak.
    private async Task<UsuarioDto?> ConverterComPapeisAsync(UserRepresentation usuario, CancellationToken cancellationToken)
    {
        var id = Uri.EscapeDataString(usuario.Id ?? string.Empty);
        var papeis = await LerAsync<MappingsRepresentation>($"users/{id}/role-mappings", cancellationToken);
        if (papeis is null)
            return null;

        var client = Uri.EscapeDataString(await cache.GetOrCreateAsync(
            ChaveClientAdministracao, LerIdClientAdministracaoAsync, OpcoesCacheClientAdministracao, cancellationToken: cancellationToken));
        var administracao = await LerAsync<List<RoleRepresentation>>(
            $"users/{id}/role-mappings/clients/{client}/composite", cancellationToken);

        return administracao is null ? null : UsuarioMapper.Converter(usuario, papeis, administracao);
    }

    // A conta de serviço não lista os clients: o id do realm-management sai dos papéis diretos dela, que vêm desse
    // client. Sem ele, a leitura falha, para nenhum alvo passar como se não administrasse o Keycloak.
    private async ValueTask<string> LerIdClientAdministracaoAsync(CancellationToken cancellationToken)
    {
        var contaDeServico = Uri.EscapeDataString($"service-account-{opcoes.Value.ClientId}");
        var encontradas = await LerAsync<List<UserRepresentation>>($"users?username={contaDeServico}&exact=true", cancellationToken) ?? [];
        var papeis = encontradas.FirstOrDefault()?.Id is { } id
            ? await LerAsync<MappingsRepresentation>($"users/{Uri.EscapeDataString(id)}/role-mappings", cancellationToken)
            : null;

        return papeis?.ClientMappings?.GetValueOrDefault(ClientAdministracaoKeycloak)?.Id
            ?? throw new InvalidOperationException("O client realm-management não foi achado nos papéis da conta de serviço.");
    }

    private async Task AdicionarPapelAsync(string id, string papel, CancellationToken cancellationToken) =>
        await EscreverAsync(
            HttpMethod.Post, $"users/{Uri.EscapeDataString(id)}/role-mappings/realm",
            new[] { await LerPapelAsync(papel, cancellationToken) }, cancellationToken);

    // O Keycloak só dá ou tira o papel com o id e o nome dele.
    private async Task<RoleRepresentation> LerPapelAsync(string papel, CancellationToken cancellationToken)
    {
        var representacao = await LerAsync<RoleRepresentation>($"roles/{Uri.EscapeDataString(papel)}", cancellationToken)
            ?? throw new InvalidOperationException("O papel do perfil não existe no realm.");

        return new RoleRepresentation(representacao.Id, representacao.Name);
    }

    // Último passo, de melhor esforço: se só ele falhar, a mudança já valeu e a sessão cai na renovação seguinte. O
    // Keycloak já mudou, então vai até o fim mesmo se quem chamou desistir.
    private async Task EncerrarSessoesAsync(string id)
    {
        try
        {
            using var resposta = await keycloak.EnviarAsync(
                HttpMethod.Post, $"users/{Uri.EscapeDataString(id)}/logout", null, CancellationToken.None);
            if (!resposta.IsSuccessStatusCode)
                logger.LogWarning("As sessões do usuário {Id} não foram encerradas (status {Status}).", id, (int)resposta.StatusCode);
        }
        catch (Exception excecao)
        {
            logger.LogWarning("As sessões do usuário {Id} não foram encerradas ({Falha}).", id, excecao.GetType().Name);
        }
    }

    private async Task EscreverAsync(HttpMethod metodo, string caminho, object? corpo, CancellationToken cancellationToken)
    {
        using var resposta = await keycloak.EnviarAsync(metodo, caminho, corpo, cancellationToken);
        await GarantirEscritaAsync(resposta, cancellationToken);
    }

    private static string IdCriado(HttpResponseMessage resposta)
    {
        var endereco = resposta.Headers.Location
            ?? throw new InvalidOperationException("O Keycloak não devolveu o endereço do usuário criado.");
        var caminho = endereco.IsAbsoluteUri ? endereco.AbsolutePath : endereco.OriginalString;

        return Uri.UnescapeDataString(caminho.TrimEnd('/').Split('/')[^1]);
    }

    // Tradução das respostas de escrita. O corpo nunca vai para a exceção; do 400, só o errorMessage vai para o log.
    private async Task GarantirEscritaAsync(HttpResponseMessage resposta, CancellationToken cancellationToken)
    {
        if (resposta.IsSuccessStatusCode)
            return;

        switch (resposta.StatusCode)
        {
            case HttpStatusCode.NotFound:
                throw new NotFoundException(CodigoNaoEncontrado, "Usuário não encontrado.");
            case HttpStatusCode.Conflict:
                throw new ConflictException("usuarios.email_em_uso", "Já existe um usuário com este e-mail.");
            case HttpStatusCode.BadRequest:
                logger.LogWarning("O Keycloak recusou os dados do usuário: {Erro}.", await LerErroAsync(resposta, cancellationToken));
                throw new ValidationException(DadosRecusados, [new ValidationFailure(string.Empty, DadosRecusados)]);
            default:
                throw Recusa(resposta);
        }
    }

    private static async Task<string?> LerErroAsync(HttpResponseMessage resposta, CancellationToken cancellationToken)
    {
        if (resposta.Content.Headers.ContentType?.MediaType != "application/json")
            return null;

        var erro = await resposta.Content.ReadFromJsonAsync<ErrorRepresentation>(cancellationToken);
        return erro?.ErrorMessage ?? string.Join(", ", erro?.Errors?.Select(item => item.ErrorMessage).OfType<string>() ?? []);
    }

    // 404 é "não existe"; outra resposta fora de 2xx é recusa do Keycloak (credencial ou permissão), sem o corpo.
    private async Task<T?> LerAsync<T>(string caminho, CancellationToken cancellationToken) where T : class
    {
        using var resposta = await keycloak.EnviarAsync(HttpMethod.Get, caminho, null, cancellationToken);
        if (resposta.StatusCode == HttpStatusCode.NotFound)
            return null;
        if (!resposta.IsSuccessStatusCode)
            throw Recusa(resposta);

        return await resposta.Content.ReadFromJsonAsync<T>(cancellationToken);
    }

    private static InvalidOperationException Recusa(HttpResponseMessage resposta) =>
        new($"O Keycloak recusou a chamada da gestão de usuários (status {(int)resposta.StatusCode}).");
}
