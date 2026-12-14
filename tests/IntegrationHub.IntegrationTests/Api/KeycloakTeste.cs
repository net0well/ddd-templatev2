using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace IntegrationHub.IntegrationTests.Api;

// Keycloak de verdade, na mesma imagem do AppHost, com o realm do dev importado do zero. A senha dos usuários de teste, os
// segredos dos clients, que o realm lê do ambiente, e a senha do administrador do Keycloak (que prepara o que a conta de
// serviço não pode criar, como grupos e papéis compostos) são gerados a cada execução.
public sealed class KeycloakTeste : IAsyncLifetime
{
    public const string Realm = "integrationhub";
    public const string ClientGestaoUsuarios = "integrationhub-gestao-usuarios";

    private const int Porta = 8080;
    private const string AdministradorKeycloak = "admin-dos-testes";

    private readonly IContainer _keycloak;
    private readonly HttpClient _http = new();

    public KeycloakTeste()
    {
        _keycloak = new ContainerBuilder("quay.io/keycloak/keycloak:26.8")
            .WithCommand("start-dev", "--import-realm")
            .WithResourceMapping(FilePath.Of(CaminhoDoRealm()), DirectoryPath.Of("/opt/keycloak/data/import/"))
            .WithEnvironment("SENHA_USUARIOS_TESTE", SenhaUsuariosTeste)
            .WithEnvironment("SEGREDO_CLIENT_WEB", SegredoGerado())
            .WithEnvironment("SEGREDO_CLIENT_GESTAO_USUARIOS", SegredoClientGestaoUsuarios)
            .WithEnvironment("KC_BOOTSTRAP_ADMIN_USERNAME", AdministradorKeycloak)
            .WithEnvironment("KC_BOOTSTRAP_ADMIN_PASSWORD", SenhaAdministradorKeycloak)
            .WithPortBinding(Porta, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(requisicao => requisicao
                .ForPort(Porta)
                .ForPath($"/realms/{Realm}/.well-known/openid-configuration")))
            .Build();
    }

    public string SenhaUsuariosTeste { get; } = SegredoGerado();

    public string SegredoClientGestaoUsuarios { get; } = SegredoGerado();

    private string SenhaAdministradorKeycloak { get; } = SegredoGerado();

    // O mesmo endereço emite o token e atende a Admin API: a audiência da Admin API depende dele.
    public Uri Url => new($"http://{_keycloak.Hostname}:{_keycloak.GetMappedPublicPort(Porta)}");

    public async ValueTask InitializeAsync() => await _keycloak.StartAsync();

    public async ValueTask DisposeAsync()
    {
        _http.Dispose();
        await _keycloak.DisposeAsync();
    }

    public Task<string> PedirTokenDaContaDeServicoAsync(CancellationToken cancellationToken) =>
        PedirTokenAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = ClientGestaoUsuarios,
            ["client_secret"] = SegredoClientGestaoUsuarios,
            ["scope"] = "kc-admin-api"
        }, cancellationToken);

    // Administrador do realm master, pelo admin-cli: só para preparar os casos dos testes.
    public Task<string> PedirTokenDoAdministradorDoKeycloakAsync(CancellationToken cancellationToken) =>
        PedirTokenAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = "admin-cli",
            ["username"] = AdministradorKeycloak,
            ["password"] = SenhaAdministradorKeycloak
        }, cancellationToken, "master");

    // Login direto pelo client de desenvolvimento, com a senha dos usuários de teste.
    public Task<string> PedirTokenDoUsuarioAsync(string usuario, CancellationToken cancellationToken) =>
        PedirTokenAsync(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = "integrationhub-dev",
            ["username"] = usuario,
            ["password"] = SenhaUsuariosTeste
        }, cancellationToken);

    public async Task<HttpResponseMessage> ChamarAdminApiAsync(
        HttpMethod metodo, string caminho, string token, object? corpo, CancellationToken cancellationToken)
    {
        using var requisicao = new HttpRequestMessage(metodo, new Uri(Url, caminho));
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (corpo is not null)
            requisicao.Content = JsonContent.Create(corpo);

        return await _http.SendAsync(requisicao, cancellationToken);
    }

    private async Task<string> PedirTokenAsync(Dictionary<string, string> campos, CancellationToken cancellationToken, string realm = Realm)
    {
        using var conteudo = new FormUrlEncodedContent(campos);
        using var resposta = await _http.PostAsync(
            new Uri(Url, $"/realms/{realm}/protocol/openid-connect/token"), conteudo, cancellationToken);
        var corpo = await resposta.Content.ReadAsStringAsync(cancellationToken);

        // O corpo de erro do Keycloak só traz o código e a descrição, sem a credencial enviada.
        if (!resposta.IsSuccessStatusCode)
            throw new InvalidOperationException($"O Keycloak recusou o pedido de token ({(int)resposta.StatusCode}): {corpo}");

        using var json = JsonDocument.Parse(corpo);
        return json.RootElement.GetProperty("access_token").GetString()!;
    }

    private static string SegredoGerado() => RandomNumberGenerator.GetHexString(40, lowercase: true);

    private static string CaminhoDoRealm()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && !File.Exists(Path.Combine(pasta.FullName, "IntegrationHub.slnx")))
            pasta = pasta.Parent;

        return Path.Combine(
            pasta?.FullName ?? throw new InvalidOperationException("IntegrationHub.slnx não encontrado acima da pasta dos testes."),
            "src", "IntegrationHub.AppHost", "Realms", "integrationhub-realm.json");
    }
}
