using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using IntegrationHub.Application.Commands.Usuarios.CriarUsuario;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Usuarios;
using IntegrationHub.Identity;
using IntegrationHub.Identity.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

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
        var token = await keycloak.PedirTokenDoUsuarioAsync("admin.teste@integrationhub.local", TestContext.Current.CancellationToken);

        PapeisDoHub(token).ShouldBe(["hub.admin", "hub.analista"], ignoreOrder: true);
    }

    [Fact]
    public async Task DeveTrazerSoHubAnalistaNoTokenDoConsultaTeste_QuandoPedirOTokenAoKeycloak()
    {
        var token = await keycloak.PedirTokenDoUsuarioAsync("consulta.teste@integrationhub.local", TestContext.Current.CancellationToken);

        PapeisDoHub(token).ShouldBe(["hub.analista"]);
    }

    [Fact]
    public async Task DeveTrazerONomeCompletoNoToken_QuandoPedirOTokenAoKeycloak()
    {
        var token = await keycloak.PedirTokenDoUsuarioAsync("admin.teste@integrationhub.local", TestContext.Current.CancellationToken);

        using var conteudo = Conteudo(token);

        conteudo.RootElement.GetProperty("name").GetString().ShouldBe("Admin Teste");
    }

    // O NomeUsuario() espelha o perfil de usuário do Keycloak: cada caractere que o Keycloak recusa em nome o hub recusa
    // antes, e o que ele aceita o hub também aceita. Sem isso, o admin veria o 400 genérico do Keycloak.
    [Fact]
    public async Task DeveRecusarONomeComCaractereProibido_QuandoCriarPelaAdminApi()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var token = await keycloak.PedirTokenDaContaDeServicoAsync(cancellationToken);
        var validator = new CriarUsuarioValidator();
        var candidatos = Enumerable.Range(0, 0x80).Select(codigo => (char)codigo).Where(caractere => !char.IsAsciiLetterOrDigit(caractere))
            .Concat("§´ªºáçã\u0080\u0085\u009F\u00A0\u00AD’\u200B\u2028\u2029\u202F\u3000")
            .ToList();
        var recusadosPeloKeycloak = new List<char>();
        var recusadosPeloHub = new List<char>();

        foreach (var (caractere, indice) in candidatos.Select((caractere, indice) => (caractere, indice)))
        {
            var nome = $"Ana{caractere}Maria";
            using var resposta = await keycloak.ChamarAdminApiAsync(HttpMethod.Post, $"{AdminApiDoRealm}/users", token,
                new { email = $"r13.{indice}@exemplo.com", firstName = nome, lastName = "Teste", enabled = true }, cancellationToken);
            resposta.StatusCode.ShouldBeOneOf(HttpStatusCode.Created, HttpStatusCode.BadRequest);
            if (resposta.StatusCode == HttpStatusCode.BadRequest)
            {
                (await resposta.Content.ReadAsStringAsync(cancellationToken)).ShouldContain("error-person-name-invalid-character");
                recusadosPeloKeycloak.Add(caractere);
            }
            else
            {
                using var exclusao = await keycloak.ChamarAdminApiAsync(
                    HttpMethod.Delete, resposta.Headers.Location.ShouldNotBeNull().AbsolutePath, token, null, cancellationToken);
                exclusao.StatusCode.ShouldBe(HttpStatusCode.NoContent);
            }

            var validacao = validator.Validate(new CriarUsuarioRequest(
                nome, "Teste", "ana.teste@exemplo.com", PerfilUsuario.Analista, new AutorDto(null, "Admin Teste")));
            if (validacao.Errors.Any(erro => erro.PropertyName == nameof(CriarUsuarioRequest.Nome)))
                recusadosPeloHub.Add(caractere);
        }

        Codigos(recusadosPeloHub).ShouldBe(Codigos(recusadosPeloKeycloak));
        recusadosPeloKeycloak.ShouldContain('<');
        recusadosPeloKeycloak.ShouldContain('\n');
        recusadosPeloKeycloak.ShouldNotContain('\'');
        recusadosPeloKeycloak.ShouldNotContain('-');
    }

    // Todo e-mail que o Keycloak recusa o EmailUsuario() recusa antes, para o admin ver a mensagem no campo e não o 400
    // genérico. O hub pode recusar a mais (o formato do app é mais estreito que o do Keycloak).
    [Fact]
    public async Task DeveRecusarOEmailQueOKeycloakRecusa_QuandoCriarPelaAdminApi()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var token = await keycloak.PedirTokenDaContaDeServicoAsync(cancellationToken);
        var validator = new CriarUsuarioValidator();
        string[] candidatos =
        [
            "ana souza@exemplo.com", "ana@exem plo.com", "ana\tsouza@exemplo.com", "ana\u00A0souza@exemplo.com",
            $"{new string('a', 64)}@exemplo.com", $"{new string('a', 65)}@exemplo.com", "ana.verif@exemplo..com",
            "ana..verif@exemplo.com", ".ana@exemplo.com", "ana.@exemplo.com", "ana@-exemplo.com", "ana@exemplo-.com",
            "ana@exemplo.com.", "ana@.exemplo.com", "ana@exemplo", $"ana@{new string('d', 63)}.com", $"ana@{new string('d', 64)}.com",
            "ana@exe_mplo.com", "ana@exemplo!.com", "\u00E3na@exemplo.com", "\"ana souza\"@exemplo.com", "ana(c)@exemplo.com",
            "ana@@exemplo.com", "ana,maria@exemplo.com", "ana+tag@exemplo.com", "ana'x@exemplo.com", "ana_x@exemplo.com",
            "ana<x@exemplo.com", "ana;x@exemplo.com", "ana:x@exemplo.com", "ana[x@exemplo.com", "ana\\x@exemplo.com"
        ];
        var recusadosPeloKeycloak = new List<string>();
        var recusadosPeloHub = new List<string>();

        foreach (var email in candidatos)
        {
            using var resposta = await keycloak.ChamarAdminApiAsync(HttpMethod.Post, $"{AdminApiDoRealm}/users", token,
                new { email, firstName = "Ana", lastName = "Teste", enabled = true }, cancellationToken);
            resposta.StatusCode.ShouldBeOneOf(HttpStatusCode.Created, HttpStatusCode.BadRequest);
            if (resposta.StatusCode == HttpStatusCode.BadRequest)
            {
                (await resposta.Content.ReadAsStringAsync(cancellationToken)).ShouldContain("error-invalid-email");
                recusadosPeloKeycloak.Add(email);
            }
            else
            {
                using var exclusao = await keycloak.ChamarAdminApiAsync(
                    HttpMethod.Delete, resposta.Headers.Location.ShouldNotBeNull().AbsolutePath, token, null, cancellationToken);
                exclusao.StatusCode.ShouldBe(HttpStatusCode.NoContent);
            }

            var validacao = validator.Validate(new CriarUsuarioRequest(
                "Ana", "Teste", email, PerfilUsuario.Analista, new AutorDto(null, "Admin Teste")));
            if (validacao.Errors.Any(erro => erro.PropertyName == nameof(CriarUsuarioRequest.Email)))
                recusadosPeloHub.Add(email);
        }

        recusadosPeloKeycloak.Except(recusadosPeloHub).ShouldBeEmpty();
        recusadosPeloKeycloak.ShouldContain("ana souza@exemplo.com");
        recusadosPeloKeycloak.ShouldContain($"{new string('a', 65)}@exemplo.com");
        recusadosPeloKeycloak.ShouldContain("ana.verif@exemplo..com");
        recusadosPeloKeycloak.ShouldContain("ana@-exemplo.com");
        recusadosPeloHub.ShouldNotContain($"{new string('a', 64)}@exemplo.com");
        recusadosPeloHub.ShouldNotContain($"ana@{new string('d', 63)}.com");
        recusadosPeloHub.ShouldNotContain("ana+tag@exemplo.com");
    }

    // O adapter do hub, só com as permissões da conta de serviço, vê como administrador do Keycloak quem tem papel do
    // realm-management por grupo ou por papel composto. O grupo e o papel composto são criados pelo administrador do
    // Keycloak, porque a conta de serviço não pode criar papel composto.
    [Fact]
    public async Task DeveMarcarAdministradorDoKeycloakPorGrupoEPorPapelComposto_QuandoOAdapterLerNoKeycloak()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var admin = await keycloak.PedirTokenDoAdministradorDoKeycloakAsync(cancellationToken);
        var realmManagement = (await LerAsync(admin, $"{AdminApiDoRealm}/clients?clientId=realm-management", cancellationToken))[0]
            .GetProperty("id").GetString();
        var manageUsers = Papel(await LerAsync(admin, $"{AdminApiDoRealm}/clients/{realmManagement}/roles/manage-users", cancellationToken));
        var viewUsers = Papel(await LerAsync(admin, $"{AdminApiDoRealm}/clients/{realmManagement}/roles/view-users", cancellationToken));
        var grupo = await CriarAsync(admin, $"{AdminApiDoRealm}/groups", new { name = "administradores-do-keycloak" }, cancellationToken);
        await EnviarAsync(admin, HttpMethod.Post, $"{AdminApiDoRealm}/groups/{grupo}/role-mappings/clients/{realmManagement}", new[] { manageUsers }, cancellationToken);
        await EnviarAsync(admin, HttpMethod.Post, $"{AdminApiDoRealm}/roles", new { name = "administra-usuarios-do-keycloak" }, cancellationToken);
        await EnviarAsync(admin, HttpMethod.Post, $"{AdminApiDoRealm}/roles/administra-usuarios-do-keycloak/composites", new[] { viewUsers }, cancellationToken);
        var composto = Papel(await LerAsync(admin, $"{AdminApiDoRealm}/roles/administra-usuarios-do-keycloak", cancellationToken));
        var porGrupo = await CriarUsuarioAsync(admin, "admin.por.grupo@exemplo.com", cancellationToken);
        await EnviarAsync(admin, HttpMethod.Put, $"{AdminApiDoRealm}/users/{porGrupo}/groups/{grupo}", null, cancellationToken);
        var porComposto = await CriarUsuarioAsync(admin, "admin.por.composto@exemplo.com", cancellationToken);
        await EnviarAsync(admin, HttpMethod.Post, $"{AdminApiDoRealm}/users/{porComposto}/role-mappings/realm", new[] { composto }, cancellationToken);
        var comum = await CriarUsuarioAsync(admin, "usuario.comum@exemplo.com", cancellationToken);
        using var host = HostDaGestaoDeUsuarios();
        using var escopo = host.Services.CreateScope();
        var usuarios = escopo.ServiceProvider.GetRequiredService<IUsuarioPort>();

        var lidos = new List<(string Email, bool AdministradorKeycloak)>();
        foreach (var id in new[] { porGrupo, porComposto, comum })
        {
            var usuario = (await usuarios.ObterAsync(id, cancellationToken)).ShouldNotBeNull();
            lidos.Add((usuario.Email, usuario.AdministradorKeycloak));
        }

        lidos.ShouldBe(
        [
            ("admin.por.grupo@exemplo.com", true),
            ("admin.por.composto@exemplo.com", true),
            ("usuario.comum@exemplo.com", false)
        ]);
        // A conta de serviço continua só com manage-users e view-realm.
        PapeisDoClient(await keycloak.PedirTokenDaContaDeServicoAsync(cancellationToken), "realm-management")
            .ShouldBe(["manage-users", "view-realm"], ignoreOrder: true);
    }

    // A gestão de usuários do hub, como a Api a registra, apontada para este Keycloak com o segredo da conta de serviço.
    private IHost HostDaGestaoDeUsuarios()
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{KeycloakOptions.Secao}:UrlBase"] = keycloak.Url.ToString(),
            [$"{KeycloakOptions.Secao}:ClientSecret"] = keycloak.SegredoClientGestaoUsuarios
        });
        builder.Services.AddKeycloakIdentity(builder.Configuration);

        return builder.Build();
    }

    private async Task<JsonElement> LerAsync(string token, string caminho, CancellationToken cancellationToken)
    {
        using var resposta = await keycloak.ChamarAdminApiAsync(HttpMethod.Get, caminho, token, null, cancellationToken);
        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);

        return await resposta.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
    }

    private async Task<string> CriarAsync(string token, string caminho, object corpo, CancellationToken cancellationToken)
    {
        using var resposta = await keycloak.ChamarAdminApiAsync(HttpMethod.Post, caminho, token, corpo, cancellationToken);
        resposta.StatusCode.ShouldBe(HttpStatusCode.Created);

        return resposta.Headers.Location.ShouldNotBeNull().AbsolutePath.Split('/')[^1];
    }

    private Task<string> CriarUsuarioAsync(string token, string email, CancellationToken cancellationToken) =>
        CriarAsync(token, $"{AdminApiDoRealm}/users", new { email, firstName = "Teste", lastName = "Keycloak", enabled = true }, cancellationToken);

    private async Task EnviarAsync(string token, HttpMethod metodo, string caminho, object? corpo, CancellationToken cancellationToken)
    {
        using var resposta = await keycloak.ChamarAdminApiAsync(metodo, caminho, token, corpo, cancellationToken);
        resposta.IsSuccessStatusCode.ShouldBeTrue($"{metodo} {caminho}: {(int)resposta.StatusCode}");
    }

    private static object Papel(JsonElement papel) =>
        new { id = papel.GetProperty("id").GetString(), name = papel.GetProperty("name").GetString() };

    private static string Codigos(IEnumerable<char> caracteres) =>
        string.Join(' ', caracteres.Select(caractere => $"U+{(int)caractere:X4}"));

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
