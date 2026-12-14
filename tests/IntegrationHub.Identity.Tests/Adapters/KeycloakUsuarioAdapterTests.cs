using System.Text.Json;
using FluentValidation;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Usuarios;
using IntegrationHub.Identity.Adapters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WireMock;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

namespace IntegrationHub.Identity.Tests.Adapters;

public sealed class KeycloakUsuarioAdapterTests : IDisposable
{
    private const string IdAna = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string IdBruno = "5f1d7c2a-8e3b-4a6d-9c0f-1b2e3d4c5a6b";
    private const string IdCarla = "9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d";
    private const string IdDani = "2d3e4f5a-6b7c-4d8e-9f0a-1b2c3d4e5f6a";
    private const string IdNovo = "3c4d5e6f-7a8b-4c9d-8e0f-1a2b3c4d5e6f";
    private const string IdContaDeServico = "7e6d5c4b-3a29-4f18-8e07-d6c5b4a39281";
    private const string SenhaTemporaria = "k7#Rm2Qx9!Ab4Zp_";
    private const string EmailNovo = "zuleica.quintanilha@exemplo.com";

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
        _keycloak.ResponderAdmin("GET", $"users/{IdAna}/role-mappings", 200, PapeisDoUsuario(
            [new { id = "id-analista", name = "hub.analista" }, new { id = "id-padrao", name = "default-roles-integrationhub" }]));
        ResponderContaDeServico();
        ResponderAdministracao(IdAna);
        using var host = _keycloak.CriarHost();

        var porId = await Adapter(host).ObterAsync(IdAna, TestContext.Current.CancellationToken);
        var porEmail = await Adapter(host).ObterPorEmailAsync("ana.teste@exemplo.com", TestContext.Current.CancellationToken);

        var esperado = new UsuarioDto(IdAna, "Ana", "Teste", "ana.teste@exemplo.com", PerfilUsuario.Analista, true,
            new DateTimeOffset(2026, 12, 11, 13, 1, 40, 223, TimeSpan.Zero), TrocaSenhaPendente: true, AdministradorKeycloak: false);
        porId.ShouldBe(esperado);
        porEmail.ShouldBe(esperado);
    }

    [Fact]
    public async Task DeveMarcarAdministradorDoKeycloak_QuandoOUsuarioTiverPapelEfetivoDoRealmManagement()
    {
        ResponderContaDeServico();
        foreach (var (id, nome) in new[] { (IdAna, "Ana"), (IdBruno, "Bruno"), (IdCarla, "Carla"), (IdDani, "Dani") })
            _keycloak.ResponderAdmin("GET", $"users/{id}", 200, Usuario(id, nome, $"{nome.ToLowerInvariant()}.teste@exemplo.com"));
        // Ana tem manage-users direto; Bruno, por um grupo; Carla, por um papel composto do realm; Dani só tem papel do
        // client account. Só a Ana traz o realm-management nos papéis diretos.
        _keycloak.ResponderAdmin("GET", $"users/{IdAna}/role-mappings", 200, PapeisDoUsuario(
            [new { id = "id-admin", name = "hub.admin" }],
            ("realm-management", [new { id = "id-manage-users", name = "manage-users" }])));
        _keycloak.ResponderAdmin("GET", $"users/{IdBruno}/role-mappings", 200, PapeisDoUsuario([new { id = "id-analista", name = "hub.analista" }]));
        _keycloak.ResponderAdmin("GET", $"users/{IdCarla}/role-mappings", 200, PapeisDoUsuario(
            [new { id = "id-analista", name = "hub.analista" }, new { id = "id-administra-usuarios", name = "administra-usuarios" }]));
        _keycloak.ResponderAdmin("GET", $"users/{IdDani}/role-mappings", 200, PapeisDoUsuario(
            [new { id = "id-analista", name = "hub.analista" }],
            ("account", [new { id = "id-manage-account", name = "manage-account" }])));
        ResponderAdministracao(IdAna, "manage-users");
        ResponderAdministracao(IdBruno, "manage-users");
        ResponderAdministracao(IdCarla, "view-users", "query-groups", "query-users");
        ResponderAdministracao(IdDani);
        using var host = _keycloak.CriarHost();

        var lidos = new List<UsuarioDto>();
        foreach (var id in new[] { IdAna, IdBruno, IdCarla, IdDani })
            lidos.Add((await Adapter(host).ObterAsync(id, TestContext.Current.CancellationToken)).ShouldNotBeNull());

        lidos.Select(usuario => (usuario.Id, usuario.AdministradorKeycloak, usuario.Perfil)).ShouldBe(
        [
            (IdAna, true, PerfilUsuario.Administrador),
            (IdBruno, true, PerfilUsuario.Analista),
            (IdCarla, true, PerfilUsuario.Analista),
            (IdDani, false, PerfilUsuario.Analista)
        ]);
        // O id do realm-management sai uma vez dos papéis diretos da conta de serviço e fica no cache.
        _keycloak.ChamadasAdmin().Select(chamada => chamada.Path[KeycloakFalso.CaminhoAdmin.Length..]).ShouldBe(
        [
            $"users/{IdAna}", $"users/{IdAna}/role-mappings", "users", $"users/{IdContaDeServico}/role-mappings", Efetivos(IdAna),
            $"users/{IdBruno}", $"users/{IdBruno}/role-mappings", Efetivos(IdBruno),
            $"users/{IdCarla}", $"users/{IdCarla}/role-mappings", Efetivos(IdCarla),
            $"users/{IdDani}", $"users/{IdDani}/role-mappings", Efetivos(IdDani)
        ]);
        var busca = ChamadasA("users").ShouldHaveSingleItem();
        (Parametro(busca, "username"), Parametro(busca, "exact")).ShouldBe(("service-account-integrationhub-gestao-usuarios", "true"));
    }

    // Sem o id do realm-management, ler o usuário falha: nenhum alvo passa como se não administrasse o Keycloak.
    [Fact]
    public async Task DeveFalharSemLerOsPapeisEfetivos_QuandoNaoAcharOClientRealmManagement()
    {
        using var semContaDeServico = new KeycloakFalso();
        semContaDeServico.ResponderAoToken("token-de-teste");
        foreach (var keycloak in new[] { _keycloak, semContaDeServico })
        {
            keycloak.ResponderAdmin("GET", $"users/{IdAna}", 200, Usuario(IdAna, "Ana", "ana.teste@exemplo.com"));
            keycloak.ResponderAdmin("GET", $"users/{IdAna}/role-mappings", 200, PapeisDoUsuario([new { id = "id-analista", name = "hub.analista" }]));
            keycloak.ResponderAdmin("GET", "users/*/role-mappings/clients/*/composite", 200, Array.Empty<object>());
        }
        // Uma conta de serviço com os papéis só por grupo, sem o realm-management nos diretos; na outra, ela não é achada.
        ResponderContaDeServico(("account", [new { id = "id-manage-account", name = "manage-account" }]));
        semContaDeServico.ResponderAdmin("GET", "users", 200, Array.Empty<object>(),
            ("username", "service-account-integrationhub-gestao-usuarios"), ("exact", "true"));
        using var comOsPapeisNoGrupo = _keycloak.CriarHost();
        using var semAConta = semContaDeServico.CriarHost();

        var falhas = new[]
        {
            await Should.ThrowAsync<InvalidOperationException>(() => Adapter(comOsPapeisNoGrupo).ObterAsync(IdAna, TestContext.Current.CancellationToken)),
            await Should.ThrowAsync<InvalidOperationException>(() => Adapter(semAConta).ObterAsync(IdAna, TestContext.Current.CancellationToken))
        };

        falhas.ShouldAllBe(falha => falha.Message == "O client realm-management não foi achado nos papéis da conta de serviço.");
        _keycloak.ChamadasAdmin().Concat(semContaDeServico.ChamadasAdmin())
            .Where(chamada => chamada.Path.EndsWith("/composite", StringComparison.Ordinal)).ShouldBeEmpty();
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

    [Fact]
    public async Task DeveCriarAtivoComSenhaTemporariaEOPapel_QuandoCriar()
    {
        ResponderACriacao();
        _keycloak.ResponderAdmin("GET", "roles/hub.analista", 200, new { id = "id-analista", name = "hub.analista", composite = false });
        _keycloak.ResponderAdmin("POST", $"users/{IdNovo}/role-mappings/realm", 204);
        using var host = _keycloak.CriarHost();

        var resultado = await Adapter(host).CriarAsync(
            EmailNovo, "Zuleica", "Quintanilha", PerfilUsuario.Analista, SenhaTemporaria, TestContext.Current.CancellationToken);

        resultado.ShouldBe(new ResultadoCriacaoUsuarioDto(IdNovo, PerfilAtribuido: true));
        using var criacao = Corpo(ChamadasA("users").ShouldHaveSingleItem());
        criacao.RootElement.EnumerateObject().Select(campo => campo.Name)
            .ShouldBe(["email", "firstName", "lastName", "enabled", "emailVerified", "credentials"], ignoreOrder: true);
        criacao.RootElement.GetProperty("email").GetString().ShouldBe(EmailNovo);
        criacao.RootElement.GetProperty("firstName").GetString().ShouldBe("Zuleica");
        criacao.RootElement.GetProperty("lastName").GetString().ShouldBe("Quintanilha");
        criacao.RootElement.GetProperty("enabled").GetBoolean().ShouldBeTrue();
        criacao.RootElement.GetProperty("emailVerified").GetBoolean().ShouldBeTrue();
        var credencial = criacao.RootElement.GetProperty("credentials").EnumerateArray().ShouldHaveSingleItem();
        (credencial.GetProperty("type").GetString(), credencial.GetProperty("value").GetString(), credencial.GetProperty("temporary").GetBoolean())
            .ShouldBe(("password", SenhaTemporaria, true));
        using var papel = Corpo(ChamadasA($"users/{IdNovo}/role-mappings/realm").ShouldHaveSingleItem());
        papel.RootElement.GetRawText().ShouldBe("""[{"id":"id-analista","name":"hub.analista"}]""");
    }

    [Fact]
    public async Task DeveDevolverPerfilNaoAtribuido_QuandoAAtribuicaoDoPapelFalhar()
    {
        ResponderACriacao();
        _keycloak.ResponderAdmin("GET", "roles/hub.admin", 200, new { id = "id-admin", name = "hub.admin", composite = true });
        _keycloak.ResponderAdmin("POST", $"users/{IdNovo}/role-mappings/realm", 503);
        using var host = _keycloak.CriarHost(_logs);

        var resultado = await Adapter(host).CriarAsync(
            EmailNovo, "Zuleica", "Quintanilha", PerfilUsuario.Administrador, SenhaTemporaria, TestContext.Current.CancellationToken);

        resultado.ShouldBe(new ResultadoCriacaoUsuarioDto(IdNovo, PerfilAtribuido: false));
        var aviso = _logs.Da<KeycloakUsuarioAdapter>().ShouldHaveSingleItem();
        aviso.Nivel.ShouldBe(LogLevel.Warning);
        aviso.Texto.ShouldStartWith($"O usuário {IdNovo} foi criado, mas o perfil não pôde ser atribuído (ServiceUnavailableException).");
        SemDadosPessoais(aviso.Texto);
    }

    [Fact]
    public async Task DeveRecusarSemEscreverOsValoresNoLog_QuandoOKeycloakResponder400()
    {
        _keycloak.ResponderAdmin("POST", "users", 400,
            new { field = "email", errorMessage = "error-invalid-email", @params = new[] { "email", "email-invalido-zq" } });
        using var host = _keycloak.CriarHost(_logs);

        var falha = await Should.ThrowAsync<ValidationException>(() => Adapter(host).CriarAsync(
            "email-invalido-zq", "Zuleica", "Quintanilha", PerfilUsuario.Analista, SenhaTemporaria, TestContext.Current.CancellationToken));

        falha.Message.ShouldBe("O Keycloak recusou os dados do usuário.");
        falha.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("O Keycloak recusou os dados do usuário.");
        falha.ToString().ShouldNotContain("email-invalido-zq");
        var aviso = _logs.Da<KeycloakUsuarioAdapter>().ShouldHaveSingleItem();
        aviso.Nivel.ShouldBe(LogLevel.Warning);
        aviso.Texto.ShouldStartWith("O Keycloak recusou os dados do usuário: error-invalid-email.");
        _logs.Registros.ShouldAllBe(registro => !registro.Texto.Contains("email-invalido-zq"));
        _logs.Registros.ShouldNotBeEmpty();
        foreach (var registro in _logs.Registros)
            SemDadosPessoais(registro.Texto);
    }

    [Fact]
    public async Task DeveRecusarOEmailEmUso_QuandoOKeycloakResponder409AoCriarOuEditar()
    {
        _keycloak.ResponderAdmin("POST", "users", 409, new { errorMessage = "User exists with same email" });
        _keycloak.ResponderAdmin("PUT", $"users/{IdAna}", 409, new { errorMessage = "User exists with same email" });
        using var host = _keycloak.CriarHost();

        var naCriacao = await Should.ThrowAsync<ConflictException>(() => Adapter(host).CriarAsync(
            EmailNovo, "Zuleica", "Quintanilha", PerfilUsuario.Analista, SenhaTemporaria, TestContext.Current.CancellationToken));
        var naEdicao = await Should.ThrowAsync<ConflictException>(() => Adapter(host).EditarAsync(
            IdAna, "Ana", "Teste", EmailNovo, TestContext.Current.CancellationToken));

        foreach (var falha in new[] { naCriacao, naEdicao })
        {
            falha.Codigo.ShouldBe("usuarios.email_em_uso");
            falha.Message.ShouldBe("Já existe um usuário com este e-mail.");
        }
        ChamadasA($"users/{IdNovo}/role-mappings/realm").ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveGravarSoNomeSobrenomeEEmail_QuandoEditar()
    {
        _keycloak.ResponderAdmin("PUT", $"users/{IdAna}", 204);
        using var host = _keycloak.CriarHost();

        await Adapter(host).EditarAsync(IdAna, "Ana Maria", "Teste", "ana.maria@exemplo.com", TestContext.Current.CancellationToken);

        using var edicao = Corpo(ChamadasA($"users/{IdAna}").ShouldHaveSingleItem());
        edicao.RootElement.GetRawText().ShouldBe("""{"email":"ana.maria@exemplo.com","firstName":"Ana Maria","lastName":"Teste"}""");
    }

    [Fact]
    public async Task DeveLancarNaoEncontrado_QuandoEditarUmUsuarioInexistente()
    {
        _keycloak.ResponderAdmin("PUT", $"users/{IdAna}", 404, new { error = "User not found" });
        using var host = _keycloak.CriarHost();

        var falha = await Should.ThrowAsync<NotFoundException>(() => Adapter(host).EditarAsync(
            IdAna, "Ana", "Teste", "ana.teste@exemplo.com", TestContext.Current.CancellationToken));

        falha.Codigo.ShouldBe("usuarios.usuario_nao_encontrado");
        falha.Message.ShouldBe("Usuário não encontrado.");
    }

    [Fact]
    public async Task DeveLancarErroSemOCorpo_QuandoOKeycloakResponder403()
    {
        _keycloak.ResponderAdmin("POST", "users", 403, new { error = "unknown_error", error_description = "For more on this error consult the server log." });
        using var host = _keycloak.CriarHost();

        var falha = await Should.ThrowAsync<InvalidOperationException>(() => Adapter(host).CriarAsync(
            EmailNovo, "Zuleica", "Quintanilha", PerfilUsuario.Analista, SenhaTemporaria, TestContext.Current.CancellationToken));

        falha.Message.ShouldBe("O Keycloak recusou a chamada da gestão de usuários (status 403).");
        falha.ToString().ShouldNotContain("unknown_error");
    }

    [Fact]
    public async Task DeveAdicionarAntesDeTirarEEncerrarAsSessoes_QuandoTrocarOPerfil()
    {
        ResponderAosPapeis();
        foreach (var id in new[] { IdAna, IdBruno })
        {
            _keycloak.ResponderAdmin("POST", $"users/{id}/role-mappings/realm", 204);
            _keycloak.ResponderAdmin("DELETE", $"users/{id}/role-mappings/realm", 204);
        }
        _keycloak.ResponderAdmin("POST", $"users/{IdAna}/logout", 204);
        _keycloak.ResponderAdmin("POST", $"users/{IdBruno}/logout", 503);
        using var host = _keycloak.CriarHost(_logs);

        await Adapter(host).TrocarPerfilAsync(IdAna, PerfilUsuario.Administrador, TestContext.Current.CancellationToken);
        await Adapter(host).TrocarPerfilAsync(IdBruno, PerfilUsuario.Analista, TestContext.Current.CancellationToken);

        Escritas(IdAna).ShouldBe(
        [
            ("POST", $"users/{IdAna}/role-mappings/realm", """[{"id":"id-admin","name":"hub.admin"}]"""),
            ("DELETE", $"users/{IdAna}/role-mappings/realm", """[{"id":"id-analista","name":"hub.analista"}]"""),
            ("POST", $"users/{IdAna}/logout", "")
        ]);
        Escritas(IdBruno).ShouldBe(
        [
            ("POST", $"users/{IdBruno}/role-mappings/realm", """[{"id":"id-analista","name":"hub.analista"}]"""),
            ("DELETE", $"users/{IdBruno}/role-mappings/realm", """[{"id":"id-admin","name":"hub.admin"}]"""),
            ("POST", $"users/{IdBruno}/logout", "")
        ]);
        var aviso = _logs.Da<KeycloakUsuarioAdapter>().ShouldHaveSingleItem();
        aviso.Nivel.ShouldBe(LogLevel.Warning);
        aviso.Texto.ShouldStartWith($"As sessões do usuário {IdBruno} não foram encerradas (ServiceUnavailableException).");
    }

    [Fact]
    public async Task DeveDesativarEEncerrarAsSessoes_QuandoDesativar()
    {
        _keycloak.ResponderAdmin("PUT", $"users/{IdAna}", 204);
        _keycloak.ResponderAdmin("POST", $"users/{IdAna}/logout", 204);
        using var host = _keycloak.CriarHost();

        await Adapter(host).DesativarAsync(IdAna, TestContext.Current.CancellationToken);

        Escritas(IdAna).ShouldBe(
        [
            ("PUT", $"users/{IdAna}", """{"enabled":false}"""),
            ("POST", $"users/{IdAna}/logout", "")
        ]);
    }

    [Fact]
    public async Task DeveDesativarSemLancar_QuandoSoOEncerramentoDasSessoesFalhar()
    {
        _keycloak.ResponderAdmin("PUT", $"users/{IdAna}", 204);
        _keycloak.ResponderAdmin("POST", $"users/{IdAna}/logout", 403);
        using var host = _keycloak.CriarHost(_logs);

        await Adapter(host).DesativarAsync(IdAna, TestContext.Current.CancellationToken);

        ChamadasA($"users/{IdAna}").ShouldHaveSingleItem().Method.ShouldBe("PUT");
        var aviso = _logs.Da<KeycloakUsuarioAdapter>().ShouldHaveSingleItem();
        aviso.Nivel.ShouldBe(LogLevel.Warning);
        aviso.Texto.ShouldStartWith($"As sessões do usuário {IdAna} não foram encerradas (status 403).");
    }

    [Fact]
    public async Task DeveReativarSemTocarEmPapelNemSenha_QuandoReativar()
    {
        _keycloak.ResponderAdmin("PUT", $"users/{IdAna}", 204);
        using var host = _keycloak.CriarHost();

        await Adapter(host).ReativarAsync(IdAna, TestContext.Current.CancellationToken);

        Escritas(IdAna).ShouldBe([("PUT", $"users/{IdAna}", """{"enabled":true}""")]);
        _keycloak.ChamadasAdmin().Count.ShouldBe(1);
    }

    [Fact]
    public async Task DeveRedefinirComTrocaObrigatoriaEEncerrarAsSessoes_QuandoRedefinirASenha()
    {
        _keycloak.ResponderAdmin("PUT", $"users/{IdAna}/reset-password", 204);
        _keycloak.ResponderAdmin("POST", $"users/{IdAna}/logout", 204);
        using var host = _keycloak.CriarHost();

        await Adapter(host).RedefinirSenhaAsync(IdAna, SenhaTemporaria, TestContext.Current.CancellationToken);

        Escritas(IdAna).ShouldBe(
        [
            ("PUT", $"users/{IdAna}/reset-password", $$"""{"type":"password","value":"{{SenhaTemporaria}}","temporary":true}"""),
            ("POST", $"users/{IdAna}/logout", "")
        ]);
    }

    [Fact]
    public async Task DeveExcluirComDelete_QuandoExcluir()
    {
        _keycloak.ResponderAdmin("DELETE", $"users/{IdAna}", 204);
        using var host = _keycloak.CriarHost();

        await Adapter(host).ExcluirAsync(IdAna, TestContext.Current.CancellationToken);

        Escritas(IdAna).ShouldBe([("DELETE", $"users/{IdAna}", "")]);
    }

    [Fact]
    public async Task DeveLancarNaoEncontrado_QuandoAlterarUmUsuarioInexistente()
    {
        ResponderAosPapeis();
        _keycloak.ResponderAdmin("*", $"users/{IdCarla}*", 404, new { error = "User not found" });
        using var host = _keycloak.CriarHost();
        var adapter = Adapter(host);
        var cancelamento = TestContext.Current.CancellationToken;

        var falhas = new[]
        {
            await Should.ThrowAsync<NotFoundException>(() => adapter.TrocarPerfilAsync(IdCarla, PerfilUsuario.Analista, cancelamento)),
            await Should.ThrowAsync<NotFoundException>(() => adapter.DesativarAsync(IdCarla, cancelamento)),
            await Should.ThrowAsync<NotFoundException>(() => adapter.ReativarAsync(IdCarla, cancelamento)),
            await Should.ThrowAsync<NotFoundException>(() => adapter.RedefinirSenhaAsync(IdCarla, SenhaTemporaria, cancelamento)),
            await Should.ThrowAsync<NotFoundException>(() => adapter.ExcluirAsync(IdCarla, cancelamento))
        };

        falhas.ShouldAllBe(falha => falha.Codigo == "usuarios.usuario_nao_encontrado" && falha.Message == "Usuário não encontrado.");
        ChamadasA($"users/{IdCarla}/logout").ShouldBeEmpty();
    }

    public void Dispose() => _keycloak.Dispose();

    // A conta de serviço e os papéis diretos dela (por padrão, os do realm-management), de onde o adapter tira o id do
    // client realm-management.
    private void ResponderContaDeServico(params (string Client, object[] Papeis)[] dosClients)
    {
        _keycloak.ResponderAdmin("GET", "users", 200,
            new[] { new { id = IdContaDeServico, username = "service-account-integrationhub-gestao-usuarios", enabled = true } },
            ("username", "service-account-integrationhub-gestao-usuarios"), ("exact", "true"));
        _keycloak.ResponderAdmin("GET", $"users/{IdContaDeServico}/role-mappings", 200, PapeisDoUsuario([],
            dosClients.Length > 0
                ? dosClients
                : [("realm-management", [new { id = "id-manage-users", name = "manage-users" }, new { id = "id-view-realm", name = "view-realm" }])]));
    }

    // Os papéis efetivos do usuário no realm-management: diretos, por grupo e por papel composto.
    private void ResponderAdministracao(string id, params string[] papeis) =>
        _keycloak.ResponderAdmin("GET", Efetivos(id), 200, papeis.Select(papel => new { id = $"id-{papel}", name = papel }).ToArray());

    private static string Efetivos(string id) => $"users/{id}/role-mappings/clients/id-realm-management/composite";

    private void ResponderAosPapeis()
    {
        _keycloak.ResponderAdmin("GET", "roles/hub.admin", 200, new { id = "id-admin", name = "hub.admin", composite = true, clientRole = false });
        _keycloak.ResponderAdmin("GET", "roles/hub.analista", 200, new { id = "id-analista", name = "hub.analista", composite = false, clientRole = false });
    }

    // Chamadas que mudam algo no usuário, na ordem em que chegaram, com o caminho relativo e o corpo.
    private List<(string Metodo, string Caminho, string Corpo)> Escritas(string id) =>
        _keycloak.ChamadasAdmin()
            .Where(chamada => chamada.Method != "GET" && chamada.Path.StartsWith($"{KeycloakFalso.CaminhoAdmin}users/{id}", StringComparison.Ordinal))
            .Select(chamada => (chamada.Method, chamada.Path[KeycloakFalso.CaminhoAdmin.Length..], chamada.Body ?? string.Empty))
            .ToList();

    private void ResponderACriacao() =>
        _keycloak.Servidor.Given(Request.Create().WithPath(KeycloakFalso.CaminhoAdmin + "users").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(201)
                .WithHeader("Location", $"{_keycloak.Url}/admin/realms/integrationhub/users/{IdNovo}"));

    private static JsonDocument Corpo(IRequestMessage chamada) => JsonDocument.Parse(chamada.Body ?? string.Empty);

    private static void SemDadosPessoais(string texto)
    {
        texto.ShouldNotContain(EmailNovo);
        texto.ShouldNotContain("Zuleica");
        texto.ShouldNotContain("Quintanilha");
        texto.ShouldNotContain(SenhaTemporaria);
    }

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

    // Corpo do GET users/{id}/role-mappings: os papéis diretos do realm e, por client, os papéis do client.
    private static object PapeisDoUsuario(object[] doRealm, params (string Client, object[] Papeis)[] dosClients) => new
    {
        realmMappings = doRealm,
        clientMappings = dosClients.ToDictionary(
            cliente => cliente.Client,
            cliente => (object)new { id = $"id-{cliente.Client}", client = cliente.Client, mappings = cliente.Papeis })
    };

    private static object[] Usuarios(int inicio, int quantidade) =>
        Enumerable.Range(inicio, quantidade)
            .Select(numero => Usuario($"id-{numero}", $"Nome{numero}", $"usuario{numero}@exemplo.com"))
            .ToArray();
}
