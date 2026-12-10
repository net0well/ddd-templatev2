using System.Text.Json;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class RealmTests
{
    [Fact]
    public async Task DeveTerHubAdminSoNoAdminTeste_QuandoLerORealm()
    {
        var caminho = Path.Combine(PastaDaSolucao(), "src", "IntegrationHub.AppHost", "Realms", "integrationhub-realm.json");

        using var realm = JsonDocument.Parse(await File.ReadAllTextAsync(caminho, TestContext.Current.CancellationToken));

        var hubAdmin = realm.RootElement.GetProperty("roles").GetProperty("realm").EnumerateArray()
            .Where(papel => papel.GetProperty("name").GetString() == "hub.admin")
            .ShouldHaveSingleItem();
        hubAdmin.GetProperty("description").GetString().ShouldNotBeNullOrWhiteSpace();
        PapeisDoUsuario(realm, "admin.teste").ShouldContain("hub.admin");
        PapeisDoUsuario(realm, "consulta.teste").ShouldNotContain("hub.admin");
    }

    [Fact]
    public async Task DeveTerOClientWebConfidencialComPkce_QuandoLerORealm()
    {
        using var realm = await LerORealmAsync();

        var web = Client(realm, "integrationhub-web");
        var atributos = web.GetProperty("attributes");
        var configuracoesDoBff = await LerAsConfiguracoesDoBffAsync();

        web.GetProperty("publicClient").GetBoolean().ShouldBeFalse();
        web.GetProperty("clientAuthenticatorType").GetString().ShouldBe("client-secret");
        web.GetProperty("secret").GetString().ShouldBe("${SEGREDO_CLIENT_WEB}");
        web.GetProperty("standardFlowEnabled").GetBoolean().ShouldBeTrue();
        web.GetProperty("implicitFlowEnabled").GetBoolean().ShouldBeFalse();
        web.GetProperty("directAccessGrantsEnabled").GetBoolean().ShouldBeFalse();
        Textos(web.GetProperty("redirectUris")).ShouldBe(["https://localhost:7110/signin-oidc"]);
        atributos.GetProperty("pkce.code.challenge.method").GetString().ShouldBe("S256");
        atributos.GetProperty("post.logout.redirect.uris").GetString().ShouldBe("https://localhost:7110/signout-callback-oidc");
        configuracoesDoBff.ShouldNotBeEmpty();
        configuracoesDoBff.ShouldAllBe(configuracao => !configuracao.Contains("ClientSecret"));
    }

    [Fact]
    public async Task DeveDarAoWebOsEscoposEOsPapeisNoIdToken_QuandoLerORealm()
    {
        using var realm = await LerORealmAsync();

        var escoposDoWeb = Textos(Client(realm, "integrationhub-web").GetProperty("defaultClientScopes"));
        var papeis = ConfiguracaoDoMapper(realm, "roles", "realm roles");
        var usuario = ConfiguracaoDoMapper(realm, "profile", "username");
        var audiencia = ConfiguracaoDoMapper(realm, "integrationhub-api-audience", "audience integrationhub-api");

        escoposDoWeb.ShouldBe(["basic", "roles", "profile", "integrationhub-api-audience"], ignoreOrder: true);
        papeis.GetProperty("claim.name").GetString().ShouldBe("realm_access.roles");
        papeis.GetProperty("id.token.claim").GetString().ShouldBe("true");
        papeis.GetProperty("access.token.claim").GetString().ShouldBe("true");
        usuario.GetProperty("claim.name").GetString().ShouldBe("preferred_username");
        usuario.GetProperty("id.token.claim").GetString().ShouldBe("true");
        audiencia.GetProperty("included.client.audience").GetString().ShouldBe("integrationhub-api");
        audiencia.GetProperty("access.token.claim").GetString().ShouldBe("true");
    }

    [Fact]
    public async Task DeveTerNomeExibidoEPortugues_QuandoLerORealm()
    {
        using var realm = await LerORealmAsync();

        var raiz = realm.RootElement;

        raiz.GetProperty("displayName").GetString().ShouldBe("IntegrationHub");
        raiz.GetProperty("internationalizationEnabled").GetBoolean().ShouldBeTrue();
        Textos(raiz.GetProperty("supportedLocales")).ShouldBe(["pt-BR"]);
        raiz.GetProperty("defaultLocale").GetString().ShouldBe("pt-BR");
    }

    private static List<string?> PapeisDoUsuario(JsonDocument realm, string usuario) =>
        realm.RootElement.GetProperty("users").EnumerateArray()
            .Single(u => u.GetProperty("username").GetString() == usuario)
            .GetProperty("realmRoles").EnumerateArray()
            .Select(papel => papel.GetString())
            .ToList();

    private static async Task<JsonDocument> LerORealmAsync()
    {
        var caminho = Path.Combine(PastaDaSolucao(), "src", "IntegrationHub.AppHost", "Realms", "integrationhub-realm.json");

        return JsonDocument.Parse(await File.ReadAllTextAsync(caminho, TestContext.Current.CancellationToken));
    }

    private static async Task<List<string>> LerAsConfiguracoesDoBffAsync()
    {
        var arquivos = Directory.GetFiles(Path.Combine(PastaDaSolucao(), "src", "IntegrationHub.Bff"), "appsettings*.json");
        var configuracoes = new List<string>();
        foreach (var arquivo in arquivos)
            configuracoes.Add(await File.ReadAllTextAsync(arquivo, TestContext.Current.CancellationToken));

        return configuracoes;
    }

    private static JsonElement Client(JsonDocument realm, string clientId) =>
        realm.RootElement.GetProperty("clients").EnumerateArray()
            .Single(client => client.GetProperty("clientId").GetString() == clientId);

    private static JsonElement ConfiguracaoDoMapper(JsonDocument realm, string escopo, string mapper) =>
        realm.RootElement.GetProperty("clientScopes").EnumerateArray()
            .Single(e => e.GetProperty("name").GetString() == escopo)
            .GetProperty("protocolMappers").EnumerateArray()
            .Single(m => m.GetProperty("name").GetString() == mapper)
            .GetProperty("config");

    private static List<string?> Textos(JsonElement lista) =>
        lista.EnumerateArray().Select(item => item.GetString()).ToList();

    private static string PastaDaSolucao()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && !File.Exists(Path.Combine(pasta.FullName, "IntegrationHub.slnx")))
            pasta = pasta.Parent;

        return pasta?.FullName ?? throw new InvalidOperationException("IntegrationHub.slnx não encontrado acima da pasta dos testes.");
    }
}
