using System.Buffers.Text;
using System.Net;
using System.Text.Json;

namespace IntegrationHub.IntegrationTests.Api;

// O realm do dev importado num Keycloak 26.8 de verdade: o que o JSON declara precisa funcionar no token e na Admin API.
public sealed class RealmImportadoTests(KeycloakTeste keycloak) : IClassFixture<KeycloakTeste>
{
    private const string AdminApiDoRealm = $"/admin/realms/{KeycloakTeste.Realm}";

    [Fact]
    public async Task DeveListarUsuariosSoComManageUsersEViewRealm_QuandoAContaDeServicoPedirOEscopoKcAdminApi()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var token = await keycloak.PedirTokenDaContaDeServicoAsync(cancellationToken);

        using var usuarios = await keycloak.ChamarAdminApiAsync(HttpMethod.Get, $"{AdminApiDoRealm}/users", token, null, cancellationToken);

        usuarios.StatusCode.ShouldBe(HttpStatusCode.OK);
        PapeisDoClient(token, "realm-management").ShouldBe(["manage-users", "view-realm"], ignoreOrder: true);
    }

    [Fact]
    public async Task DeveRecusarAdministrarORealmOsClientsEOutroRealm_QuandoUsarAContaDeServico()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var token = await keycloak.PedirTokenDaContaDeServicoAsync(cancellationToken);

        using var alterarRealm = await keycloak.ChamarAdminApiAsync(
            HttpMethod.Put, AdminApiDoRealm, token, new { displayName = "Alterado pela conta de serviço" }, cancellationToken);
        using var criarClient = await keycloak.ChamarAdminApiAsync(
            HttpMethod.Post, $"{AdminApiDoRealm}/clients", token, new { clientId = "client-criado-pela-conta-de-servico" }, cancellationToken);
        using var outroRealm = await keycloak.ChamarAdminApiAsync(
            HttpMethod.Get, "/admin/realms/master/users", token, null, cancellationToken);

        alterarRealm.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        criarClient.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        outroRealm.StatusCode.ShouldBeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task DeveTrazerOsDoisPapeisNoTokenDoAdmin_QuandoPedirOTokenAoKeycloak()
    {
        var token = await keycloak.PedirTokenDoUsuarioAsync("admin.teste", TestContext.Current.CancellationToken);

        PapeisDoHub(token).ShouldBe(["hub.admin", "hub.analista"], ignoreOrder: true);
    }

    [Fact]
    public async Task DeveTrazerSoHubAnalistaNoTokenDoConsultaTeste_QuandoPedirOTokenAoKeycloak()
    {
        var token = await keycloak.PedirTokenDoUsuarioAsync("consulta.teste", TestContext.Current.CancellationToken);

        PapeisDoHub(token).ShouldBe(["hub.analista"]);
    }

    [Fact]
    public async Task DeveTrazerONomeCompletoNoToken_QuandoPedirOTokenAoKeycloak()
    {
        var token = await keycloak.PedirTokenDoUsuarioAsync("admin.teste", TestContext.Current.CancellationToken);

        using var conteudo = Conteudo(token);

        conteudo.RootElement.GetProperty("name").GetString().ShouldBe("Admin Teste");
    }

    // Os papéis do realm no token, sem os padrões do Keycloak (offline_access, uma_authorization e default-roles-*).
    private static List<string?> PapeisDoHub(string token)
    {
        using var conteudo = Conteudo(token);

        return conteudo.RootElement.GetProperty("realm_access").GetProperty("roles").EnumerateArray()
            .Select(papel => papel.GetString())
            .Where(papel => papel?.StartsWith("hub.", StringComparison.Ordinal) == true || papel?.StartsWith("crm.", StringComparison.Ordinal) == true)
            .ToList();
    }

    private static List<string?> PapeisDoClient(string token, string client)
    {
        using var conteudo = Conteudo(token);

        return conteudo.RootElement.GetProperty("resource_access").GetProperty(client).GetProperty("roles")
            .EnumerateArray().Select(papel => papel.GetString()).ToList();
    }

    private static JsonDocument Conteudo(string token) =>
        JsonDocument.Parse(Base64Url.DecodeFromChars(token.Split('.')[1]));
}
