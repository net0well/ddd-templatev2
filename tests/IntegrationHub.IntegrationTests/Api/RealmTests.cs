using System.Text.Json;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class RealmTests
{
    [Fact]
    public async Task DeveTerSoHubAdminCompostoPorHubAnalista_QuandoLerORealm()
    {
        var texto = await File.ReadAllTextAsync(CaminhoDoRealm(), TestContext.Current.CancellationToken);
        using var realm = JsonDocument.Parse(texto);

        var papeis = realm.RootElement.GetProperty("roles").GetProperty("realm").EnumerateArray()
            .ToDictionary(papel => papel.GetProperty("name").GetString()!);

        papeis.Keys.ShouldBe(["hub.admin", "hub.analista"], ignoreOrder: true);
        papeis["hub.analista"].GetProperty("description").GetString()
            .ShouldBe("Ver o status, consultar dados de integração e gerar exportações");
        (papeis["hub.analista"].TryGetProperty("composite", out var composto) && composto.GetBoolean()).ShouldBeFalse();
        papeis["hub.admin"].GetProperty("description").GetString()
            .ShouldBe("Tudo o que o analista faz, mais alterar dados, Swagger, Hangfire, usuários e auditoria");
        papeis["hub.admin"].GetProperty("composite").GetBoolean().ShouldBeTrue();
        Textos(papeis["hub.admin"].GetProperty("composites").GetProperty("realm")).ShouldBe(["hub.analista"]);
        texto.ShouldNotContain("crm.");
    }

    [Fact]
    public async Task DeveDarHubAdminAoAdminTesteEHubAnalistaAoConsultaTeste_QuandoLerORealm()
    {
        using var realm = await LerORealmAsync();

        PapeisDoUsuario(realm, "admin.teste@integrationhub.local").ShouldBe(["hub.admin"]);
        PapeisDoUsuario(realm, "consulta.teste@integrationhub.local").ShouldBe(["hub.analista"]);
    }

    // Com o e-mail como login, um login curto mudaria para o e-mail na primeira edição pela gestão de usuários.
    [Fact]
    public async Task DeveUsarOEmailComoLoginDosUsuariosDeTeste_QuandoLerORealm()
    {
        using var realm = await LerORealmAsync();

        var usuariosDeTeste = realm.RootElement.GetProperty("users").EnumerateArray()
            .Where(u => !u.TryGetProperty("serviceAccountClientId", out _))
            .ToList();

        usuariosDeTeste.ShouldNotBeEmpty();
        usuariosDeTeste.ShouldAllBe(u => u.GetProperty("username").GetString() == u.GetProperty("email").GetString());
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
    public async Task DeveTerOClientDeServicoComEscopoOpcionalEPapeisMinimos_QuandoLerORealm()
    {
        using var realm = await LerORealmAsync();

        var servico = Client(realm, "integrationhub-gestao-usuarios");
        var mapper = servico.GetProperty("protocolMappers").EnumerateArray().ShouldHaveSingleItem();
        var configuracao = mapper.GetProperty("config");
        var audienciaAdminApi = realm.RootElement.GetProperty("clientScopes").EnumerateArray()
            .Single(escopo => escopo.GetProperty("name").GetString() == "kc-admin-api")
            .GetProperty("protocolMappers").EnumerateArray().ShouldHaveSingleItem();
        var contaDeServico = realm.RootElement.GetProperty("users").EnumerateArray()
            .Single(u => u.GetProperty("username").GetString() == "service-account-integrationhub-gestao-usuarios");

        servico.GetProperty("publicClient").GetBoolean().ShouldBeFalse();
        servico.GetProperty("clientAuthenticatorType").GetString().ShouldBe("client-secret");
        servico.GetProperty("secret").GetString().ShouldBe("${SEGREDO_CLIENT_GESTAO_USUARIOS}");
        servico.GetProperty("serviceAccountsEnabled").GetBoolean().ShouldBeTrue();
        servico.GetProperty("standardFlowEnabled").GetBoolean().ShouldBeFalse();
        servico.GetProperty("implicitFlowEnabled").GetBoolean().ShouldBeFalse();
        servico.GetProperty("directAccessGrantsEnabled").GetBoolean().ShouldBeFalse();
        Textos(servico.GetProperty("defaultClientScopes")).ShouldBe(["basic"]);
        Textos(servico.GetProperty("optionalClientScopes")).ShouldBe(["kc-admin-api"]);
        mapper.GetProperty("protocolMapper").GetString().ShouldBe("oidc-usermodel-client-role-mapper");
        configuracao.GetProperty("usermodel.clientRoleMapping.clientId").GetString().ShouldBe("realm-management");
        configuracao.GetProperty("claim.name").GetString().ShouldBe("resource_access.${client_id}.roles");
        configuracao.GetProperty("multivalued").GetString().ShouldBe("true");
        configuracao.GetProperty("access.token.claim").GetString().ShouldBe("true");
        // A importação não liga o client ao kc-admin-api que o Keycloak cria sozinho; por isso o realm declara o escopo.
        audienciaAdminApi.GetProperty("protocolMapper").GetString().ShouldBe("oidc-admin-api-audience-mapper");
        audienciaAdminApi.GetProperty("config").GetProperty("access.token.claim").GetString().ShouldBe("true");
        contaDeServico.GetProperty("serviceAccountClientId").GetString().ShouldBe("integrationhub-gestao-usuarios");
        contaDeServico.TryGetProperty("realmRoles", out _).ShouldBeFalse();
        contaDeServico.GetProperty("clientRoles").EnumerateObject().Select(cliente => cliente.Name).ShouldBe(["realm-management"]);
        Textos(contaDeServico.GetProperty("clientRoles").GetProperty("realm-management"))
            .ShouldBe(["manage-users", "view-realm"], ignoreOrder: true);
    }

    [Fact]
    public async Task DeveUsarOEmailComoLogin_QuandoLerORealm()
    {
        using var realm = await LerORealmAsync();

        var raiz = realm.RootElement;

        raiz.GetProperty("registrationEmailAsUsername").GetBoolean().ShouldBeTrue();
        raiz.GetProperty("loginWithEmailAllowed").GetBoolean().ShouldBeTrue();
        raiz.GetProperty("duplicateEmailsAllowed").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task DeveMapearONomeCompletoNoEscopoProfile_QuandoLerORealm()
    {
        using var realm = await LerORealmAsync();

        var nomeCompleto = realm.RootElement.GetProperty("clientScopes").EnumerateArray()
            .Single(escopo => escopo.GetProperty("name").GetString() == "profile")
            .GetProperty("protocolMappers").EnumerateArray()
            .Single(mapper => mapper.GetProperty("name").GetString() == "full name");
        var configuracao = nomeCompleto.GetProperty("config");

        nomeCompleto.GetProperty("protocolMapper").GetString().ShouldBe("oidc-full-name-mapper");
        configuracao.GetProperty("access.token.claim").GetString().ShouldBe("true");
        configuracao.GetProperty("introspection.token.claim").GetString().ShouldBe("true");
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

    private static async Task<JsonDocument> LerORealmAsync() =>
        JsonDocument.Parse(await File.ReadAllTextAsync(CaminhoDoRealm(), TestContext.Current.CancellationToken));

    private static string CaminhoDoRealm() =>
        Path.Combine(PastaDaSolucao(), "src", "IntegrationHub.AppHost", "Realms", "integrationhub-realm.json");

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
