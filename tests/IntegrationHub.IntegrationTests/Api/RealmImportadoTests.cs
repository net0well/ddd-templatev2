using System.Buffers.Text;
using System.Net;
using System.Text.Json;
using IntegrationHub.Application.Commands.Usuarios.CriarUsuario;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Usuarios;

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
