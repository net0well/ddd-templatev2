using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Usuarios;
using IntegrationHub.Identity.Adapters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WireMock;

namespace IntegrationHub.Identity.Tests.Adapters;

public sealed class KeycloakUsuarioAdapterTests : IDisposable
{
    private const string IdAna = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string IdBruno = "5f1d7c2a-8e3b-4a6d-9c0f-1b2e3d4c5a6b";
    private const string IdCarla = "9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d";

    private readonly KeycloakFalso _keycloak = new();
    private readonly ColetorLogs _logs = new();

    public KeycloakUsuarioAdapterTests() => _keycloak.ResponderAoToken("token-de-teste");

    [Fact]
    public async Task DeveBuscarPorTrechoSemCaracteresEspeciais_QuandoListarComBusca()
    {
        _keycloak.ResponderAdmin("GET", "users", 200, new[] { Usuario(IdAna, "Ana", "ana.teste@exemplo.com") });
        _keycloak.ResponderAdmin("GET", "roles/*/users", 200, Array.Empty<object>());
        using var host = _keycloak.CriarHost();

        var encontrados = await Adapter(host).ListarAsync("\"*An a*\"", TestContext.Current.CancellationToken);
        var semBusca = await Adapter(host).ListarAsync(null, TestContext.Current.CancellationToken);

        encontrados.Select(usuario => usuario.Id).ShouldBe([IdAna]);
        semBusca.Select(usuario => usuario.Id).ShouldBe([IdAna]);
        var listagens = ChamadasA("users");
        Parametro(listagens[0], "search").ShouldBe("*An a*");
        listagens[1].Query?.ContainsKey("search").ShouldNotBe(true);
    }

    [Fact]
    public async Task DeveLerAsPaginasAteAIncompleta_QuandoListarSemBusca()
    {
        _keycloak.ResponderAdmin("GET", "users", 200, Usuarios(0, 100), ("first", "0"));
        _keycloak.ResponderAdmin("GET", "users", 200, Usuarios(100, 100), ("first", "100"));
        _keycloak.ResponderAdmin("GET", "users", 200, Usuarios(200, 50), ("first", "200"));
        _keycloak.ResponderAdmin("GET", "roles/*/users", 200, Array.Empty<object>());
        using var host = _keycloak.CriarHost(_logs);

        var usuarios = await Adapter(host).ListarAsync(null, TestContext.Current.CancellationToken);

        usuarios.Count.ShouldBe(250);
        usuarios.Select(usuario => usuario.Id).Distinct().Count().ShouldBe(250);
        ChamadasA("users").Select(chamada => (Parametro(chamada, "first"), Parametro(chamada, "max")))
            .ShouldBe([("0", "100"), ("100", "100"), ("200", "100")]);
        _logs.Da<KeycloakUsuarioAdapter>().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveParaNoMaximoComAviso_QuandoORealmTiverMaisUsuariosQueOMaximo()
    {
        _keycloak.ResponderAdmin("GET", "users", 200, Usuarios(0, 100));
        _keycloak.ResponderAdmin("GET", "roles/*/users", 200, Array.Empty<object>());
        using var host = _keycloak.CriarHost(_logs, maximoUsuarios: 100);

        var usuarios = await Adapter(host).ListarAsync(null, TestContext.Current.CancellationToken);

        usuarios.Count.ShouldBe(100);
        ChamadasA("users").Count.ShouldBe(1);
        var aviso = _logs.Da<KeycloakUsuarioAdapter>().ShouldHaveSingleItem();
        aviso.Nivel.ShouldBe(LogLevel.Warning);
        aviso.Texto.ShouldStartWith("A lista de usuários parou no máximo configurado, com 100 usuários lidos.");
        aviso.Texto.ShouldNotContain("@exemplo.com");
        aviso.Texto.ShouldNotContain("Nome");
    }

    [Fact]
    public async Task DeveCalcularOPerfilPelosPapeisDiretos_QuandoListar()
    {
        _keycloak.ResponderAdmin("GET", "users", 200, new[]
        {
            Usuario(IdAna, "Ana", "ana.teste@exemplo.com"),
            Usuario(IdBruno, "Bruno", "bruno.teste@exemplo.com"),
            Usuario(IdCarla, "Carla", "carla.teste@exemplo.com")
        });
        _keycloak.ResponderAdmin("GET", "roles/hub.admin/users", 200, new[] { Usuario(IdAna, "Ana", "ana.teste@exemplo.com") });
        _keycloak.ResponderAdmin("GET", "roles/hub.analista/users", 200, new[]
        {
            Usuario(IdAna, "Ana", "ana.teste@exemplo.com"),
            Usuario(IdBruno, "Bruno", "bruno.teste@exemplo.com")
        });
        using var host = _keycloak.CriarHost();

        var usuarios = await Adapter(host).ListarAsync(null, TestContext.Current.CancellationToken);

        usuarios.ShouldBe(
        [
            new UsuarioResumoDto(IdAna, "Ana", "Teste", "ana.teste@exemplo.com", PerfilUsuario.Administrador, true),
            new UsuarioResumoDto(IdBruno, "Bruno", "Teste", "bruno.teste@exemplo.com", PerfilUsuario.Analista, true),
            new UsuarioResumoDto(IdCarla, "Carla", "Teste", "carla.teste@exemplo.com", PerfilUsuario.SemPerfil, true)
        ]);
    }

    [Fact]
    public async Task DeveDevolverNulo_QuandoOUsuarioNaoExistir()
    {
        _keycloak.ResponderAdmin("GET", $"users/{IdAna}", 404, new { error = "User not found" });
        using var host = _keycloak.CriarHost();

        var usuario = await Adapter(host).ObterAsync(IdAna, TestContext.Current.CancellationToken);

        usuario.ShouldBeNull();
    }

    [Fact]
    public async Task DeveLerOUsuarioComOsPapeisDiretos_QuandoObterPorIdOuPorEmail()
    {
        var ana = Usuario(IdAna, "Ana", "ana.teste@exemplo.com", requiredActions: ["UPDATE_PASSWORD"]);
        _keycloak.ResponderAdmin("GET", $"users/{IdAna}", 200, ana);
        _keycloak.ResponderAdmin("GET", "users", 200, new[] { ana }, ("email", "ana.teste@exemplo.com"), ("exact", "true"));
        _keycloak.ResponderAdmin("GET", $"users/{IdAna}/role-mappings/realm", 200, new[]
        {
            new { id = "id-analista", name = "hub.analista" },
            new { id = "id-padrao", name = "default-roles-integrationhub" }
        });
        using var host = _keycloak.CriarHost();

        var porId = await Adapter(host).ObterAsync(IdAna, TestContext.Current.CancellationToken);
        var porEmail = await Adapter(host).ObterPorEmailAsync("ana.teste@exemplo.com", TestContext.Current.CancellationToken);

        var esperado = new UsuarioDto(IdAna, "Ana", "Teste", "ana.teste@exemplo.com", PerfilUsuario.Analista, true,
            new DateTimeOffset(2026, 12, 11, 13, 1, 40, 223, TimeSpan.Zero), TrocaSenhaPendente: true);
        porId.ShouldBe(esperado);
        porEmail.ShouldBe(esperado);
    }

    [Fact]
    public async Task DeveContarSoOsAdministradoresAtivos_QuandoListarOsAdministradores()
    {
        _keycloak.ResponderAdmin("GET", "roles/hub.admin/users", 200, new[]
        {
            Usuario(IdAna, "Ana", "ana.teste@exemplo.com"),
            Usuario(IdBruno, "Bruno", "bruno.teste@exemplo.com", ativo: false),
            Usuario(IdCarla, "Carla", "carla.teste@exemplo.com")
        });
        using var host = _keycloak.CriarHost();

        var ativos = await Adapter(host).ListarAdministradoresAtivosAsync(TestContext.Current.CancellationToken);

        ativos.ShouldBe([IdAna, IdCarla], ignoreOrder: true);
    }

    [Fact]
    public async Task DeveEscaparOIdNoCaminho_QuandoOIdTiverCaractereEspecial()
    {
        _keycloak.ResponderAdmin("GET", "*", 404, new { error = "User not found" });
        using var host = _keycloak.CriarHost();

        var usuario = await Adapter(host).ObterAsync("../roles/hub.admin?filtro", TestContext.Current.CancellationToken);

        usuario.ShouldBeNull();
        var chamada = _keycloak.ChamadasAdmin().ShouldHaveSingleItem();
        chamada.Url.ShouldEndWith("/admin/realms/integrationhub/users/..%2Froles%2Fhub.admin%3Ffiltro");
        (chamada.Query ?? new Dictionary<string, WireMock.Types.WireMockList<string>>()).ShouldBeEmpty();
    }

    public void Dispose() => _keycloak.Dispose();

    private static IUsuarioPort Adapter(IHost host) => host.Services.CreateScope().ServiceProvider.GetRequiredService<IUsuarioPort>();

    private List<IRequestMessage> ChamadasA(string caminho) =>
        _keycloak.ChamadasAdmin().Where(chamada => chamada.Path == KeycloakFalso.CaminhoAdmin + caminho).ToList();

    private static string Parametro(IRequestMessage chamada, string nome) => chamada.Query?[nome].Single() ?? string.Empty;

    private static object Usuario(string id, string nome, string email, bool ativo = true, string[]? requiredActions = null) => new
    {
        id,
        username = email,
        firstName = nome,
        lastName = "Teste",
        email,
        emailVerified = true,
        enabled = ativo,
        createdTimestamp = 1796994100223,
        requiredActions = requiredActions ?? []
    };

    private static object[] Usuarios(int inicio, int quantidade) =>
        Enumerable.Range(inicio, quantidade)
            .Select(numero => Usuario($"id-{numero}", $"Nome{numero}", $"usuario{numero}@exemplo.com"))
            .ToArray();
}
