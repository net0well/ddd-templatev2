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
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Identity.Adapters;

// Só lê e mexe nos papéis hub.admin e hub.analista. Os logs levam só o id do usuário e o status, nunca nome, e-mail ou termo.
public sealed class KeycloakUsuarioAdapter(
    KeycloakAdminClient keycloak,
    IOptions<KeycloakOptions> opcoes,
    ILogger<KeycloakUsuarioAdapter> logger) : IUsuarioPort, IInjectScoped
{
    private const int TamanhoPagina = 100;
    private const string CodigoNaoEncontrado = "usuarios.usuario_nao_encontrado";
    private const string DadosRecusados = "O Keycloak recusou os dados do usuário.";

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

        // O usuário já existe: falha ao dar o perfil vira resultado, para a senha não se perder.
        try
        {
            await AdicionarPapelAsync(id, papel, cancellationToken);
        }
        catch (Exception excecao) when (excecao is not OperationCanceledException)
        {
            logger.LogWarning("O usuário {Id} foi criado, mas o perfil não pôde ser atribuído ({Falha}).", id, excecao.GetType().Name);
            return new ResultadoCriacaoUsuarioDto(id, PerfilAtribuido: false);
        }

        return new ResultadoCriacaoUsuarioDto(id, PerfilAtribuido: true);
    }

    public async Task EditarAsync(string id, string nome, string sobrenome, string email, CancellationToken cancellationToken)
    {
        var dados = new UserRepresentation { FirstName = nome, LastName = sobrenome, Email = email };

        using var resposta = await keycloak.EnviarAsync(HttpMethod.Put, $"users/{Uri.EscapeDataString(id)}", dados, cancellationToken);
        await GarantirEscritaAsync(resposta, cancellationToken);
    }

    public Task TrocarPerfilAsync(string id, PerfilUsuario perfil, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task DesativarAsync(string id, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task ReativarAsync(string id, CancellationToken cancellationToken) => throw new NotImplementedException();

    public Task RedefinirSenhaAsync(string id, string senhaTemporaria, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    public Task ExcluirAsync(string id, CancellationToken cancellationToken) => throw new NotImplementedException();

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

    private async Task<UsuarioDto?> ConverterComPapeisAsync(UserRepresentation usuario, CancellationToken cancellationToken)
    {
        var papeis = await LerAsync<List<RoleRepresentation>>(
            $"users/{Uri.EscapeDataString(usuario.Id ?? string.Empty)}/role-mappings/realm", cancellationToken);

        return papeis is null ? null : UsuarioMapper.Converter(usuario, papeis.Select(papel => papel.Name).OfType<string>());
    }

    private async Task AdicionarPapelAsync(string id, string papel, CancellationToken cancellationToken)
    {
        var representacao = await LerAsync<RoleRepresentation>($"roles/{Uri.EscapeDataString(papel)}", cancellationToken)
            ?? throw new InvalidOperationException("O papel do perfil não existe no realm.");

        using var resposta = await keycloak.EnviarAsync(
            HttpMethod.Post, $"users/{Uri.EscapeDataString(id)}/role-mappings/realm",
            new[] { new RoleRepresentation(representacao.Id, representacao.Name) }, cancellationToken);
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
