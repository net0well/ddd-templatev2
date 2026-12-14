using System.Text.Json;
using Alba;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace IntegrationHub.IntegrationTests.Api.Usuarios;

public sealed class LerUsuariosTests(Infraestrutura infraestrutura)
{
    private const string IdAna = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string IdBruno = "1c2d3e4f-5a6b-4c7d-8e9f-0a1b2c3d4e5f";
    private const string IdCarla = "2d3e4f5a-6b7c-4d8e-9f0a-1b2c3d4e5f6a";

    private static readonly string TokenAdmin = TokenTeste.Gerar("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", ["hub.admin", "hub.analista"]);

    [Fact]
    public async Task DeveListarOsUsuariosComPerfilESituacao_QuandoUmHubAdminChamar()
    {
        using var keycloak = new KeycloakFalso();
        // Fora da ordem de nome: um de cada perfil e um desativado.
        keycloak.Cadastrar(
            new UsuarioFalso(IdCarla, "Carla", "Lima", "carla@exemplo.com", []),
            new UsuarioFalso(IdBruno, "Bruno", "Souza", "bruno@exemplo.com", [KeycloakFalso.PapelAnalista], Ativo: false),
            new UsuarioFalso(IdAna, "Ana", "Teste", "ana@exemplo.com", [KeycloakFalso.PapelAdministrador]));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await ChamarAsync(host, "/api/v1/usuarios", 200);

        SemCache(resultado);
        var pagina = await resultado.ReadAsJsonAsync<JsonElement>();
        pagina.GetProperty("itens").EnumerateArray().Select(Resumo).ShouldBe(
        [
            $"{IdAna}|Ana|Teste|ana@exemplo.com|Administrador|True",
            $"{IdBruno}|Bruno|Souza|bruno@exemplo.com|Analista|False",
            $"{IdCarla}|Carla|Lima|carla@exemplo.com|SemPerfil|True",
        ]);
        pagina.GetProperty("pagina").GetInt32().ShouldBe(1);
        pagina.GetProperty("tamanhoPagina").GetInt32().ShouldBe(20);
        pagina.GetProperty("temProximaPagina").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task DeveListarSoOsUsuariosDaBusca_QuandoBuscarPeloNomeOuEmail()
    {
        using var keycloak = new KeycloakFalso();
        var ana = new UsuarioFalso(IdAna, "Ana", "Teste", "ana@exemplo.com", [KeycloakFalso.PapelAnalista]);
        // Só o pedido com search=*ana* recebe a lista: sem a busca, a lista viria vazia.
        keycloak.ResponderLista("ana", ana);
        keycloak.ResponderPapeis(ana);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await ChamarAsync(host, "/api/v1/usuarios?busca=ana", 200);

        var pagina = await resultado.ReadAsJsonAsync<JsonElement>();
        pagina.GetProperty("itens").EnumerateArray().Select(Resumo).ShouldBe([$"{IdAna}|Ana|Teste|ana@exemplo.com|Analista|True"]);
    }

    [Fact]
    public async Task DeveDevolverODetalheComCriadoEmETrocaPendente_QuandoUmHubAdminAbrirUmUsuario()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Cadastrar(
            new UsuarioFalso(IdAna, "Ana", "Teste", "ana@exemplo.com", [KeycloakFalso.PapelAnalista],
                CriadoEmMilissegundos: 1_765_456_789_123, AcoesPendentes: ["UPDATE_PASSWORD"]),
            new UsuarioFalso(IdBruno, "Bruno", "Souza", "bruno@exemplo.com", [KeycloakFalso.PapelAdministrador], Ativo: false));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var comTrocaPendente = await ChamarAsync(host, $"/api/v1/usuarios/{IdAna}", 200);
        var semTrocaPendente = await ChamarAsync(host, $"/api/v1/usuarios/{IdBruno}", 200);

        SemCache(comTrocaPendente);
        Detalhe(await comTrocaPendente.ReadAsJsonAsync<JsonElement>())
            .ShouldBe($"{IdAna}|Ana|Teste|ana@exemplo.com|Analista|True|2025-12-11T12:39:49.123+00:00|True");
        Detalhe(await semTrocaPendente.ReadAsJsonAsync<JsonElement>())
            .ShouldBe($"{IdBruno}|Bruno|Souza|bruno@exemplo.com|Administrador|False|2025-12-11T00:00:00+00:00|False");
    }

    [Fact]
    public async Task DeveResponder404_QuandoOUsuarioNaoExistir()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Responder("GET", $"users/{IdAna}", 404);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await ChamarAsync(host, $"/api/v1/usuarios/{IdAna}", 404);

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("usuarios.usuario_nao_encontrado");
        problema.GetProperty("detail").GetString().ShouldBe("Usuário não encontrado.");
    }

    // Id que não é GUID nem chega ao handler: a rota não existe.
    [Fact]
    public async Task DeveRecusarSemChamarOKeycloak_QuandoOIdOuAPaginaForemInvalidos()
    {
        using var keycloak = new KeycloakFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var idInvalido = await ChamarAsync(host, "/api/v1/usuarios/nao-e-um-id", 404);
        var paginaGrande = await ChamarAsync(host, "/api/v1/usuarios?tamanhoPagina=101", 400);

        var problemaDoId = await idInvalido.ReadAsJsonAsync<JsonElement>();
        problemaDoId.GetProperty("codigo").GetString().ShouldBe("comum.nao_encontrado");
        var problemaDaPagina = await paginaGrande.ReadAsJsonAsync<JsonElement>();
        problemaDaPagina.GetProperty("codigo").GetString().ShouldBe("comum.validacao");
        problemaDaPagina.GetProperty("errors").TryGetProperty("tamanhoPagina", out _).ShouldBeTrue();
        keycloak.Chamadas().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder404SemLogDeErro_QuandoOIdNaoForGuid()
    {
        var coletor = new ColetorLogs();
        using var keycloak = new KeycloakFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, builder =>
        {
            keycloak.Configurar(builder);
            builder.ConfigureLogging(logging => logging.AddProvider(coletor));
        });
        // CR e LF no id tentavam forjar uma linha no log de texto.
        const string IdForjado = "x%0D%0Afail%3A%20LINHA-FORJADA";
        (string Metodo, string Url, object? Corpo)[] rotas =
        [
            ("GET", $"/api/v1/usuarios/{IdForjado}", null),
            ("PUT", $"/api/v1/usuarios/{IdForjado}", new { nome = "Ana", sobrenome = "Teste", email = "ana@exemplo.com" }),
            ("PUT", $"/api/v1/usuarios/{IdForjado}/perfil", new { perfil = "Administrador" }),
            ("POST", $"/api/v1/usuarios/{IdForjado}/desativacoes", null),
            ("POST", $"/api/v1/usuarios/{IdForjado}/reativacoes", null),
            ("POST", $"/api/v1/usuarios/{IdForjado}/senhas-temporarias", null),
            ("DELETE", $"/api/v1/usuarios/{IdForjado}", null),
        ];

        var resultados = new List<string>();
        foreach (var (metodo, url, corpo) in rotas)
        {
            var resultado = await host.Scenario(cenario =>
            {
                if (corpo is null)
                    cenario.Post.Url(url);
                else
                    cenario.Post.Json(corpo).ToUrl(url);
                cenario.ConfigureHttpContext(contexto => contexto.Request.Method = metodo);
                cenario.WithBearerToken(TokenAdmin);
                cenario.IgnoreStatusCode();
            });
            var problema = await resultado.ReadAsJsonAsync<JsonElement>();
            resultados.Add($"{metodo} {url}: {resultado.Context.Response.StatusCode} {problema.GetProperty("codigo").GetString()}");
        }

        resultados.ShouldBe(rotas.Select(rota => $"{rota.Metodo} {rota.Url}: 404 comum.nao_encontrado"));
        keycloak.Chamadas().ShouldBeEmpty();
        coletor.Erros.ShouldBeEmpty();
        coletor.Registros.Where(registro => registro.Contains("LINHA-FORJADA")).ShouldBeEmpty();
    }

    private static Task<IScenarioResult> ChamarAsync(IAlbaHost host, string url, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            cenario.WithBearerToken(TokenAdmin);
            cenario.StatusCodeShouldBe(status);
        });

    // Dados pessoais nunca ficam em cache.
    private static void SemCache(IScenarioResult resultado)
    {
        resultado.Context.Response.Headers.CacheControl.ToString().ShouldBe("no-store,no-cache");
        resultado.Context.Response.Headers.Pragma.ToString().ShouldBe("no-cache");
    }

    private static string Resumo(JsonElement usuario) =>
        $"{usuario.GetProperty("id").GetString()}|{usuario.GetProperty("nome").GetString()}|{usuario.GetProperty("sobrenome").GetString()}|" +
        $"{usuario.GetProperty("email").GetString()}|{usuario.GetProperty("perfil").GetString()}|{usuario.GetProperty("ativo").GetBoolean()}";

    private static string Detalhe(JsonElement usuario) =>
        $"{Resumo(usuario)}|{usuario.GetProperty("criadoEm").GetString()}|{usuario.GetProperty("trocaSenhaPendente").GetBoolean()}";
}
