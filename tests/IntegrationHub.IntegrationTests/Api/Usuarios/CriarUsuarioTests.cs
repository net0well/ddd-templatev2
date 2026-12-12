using System.Text.Json;
using Alba;

namespace IntegrationHub.IntegrationTests.Api.Usuarios;

public sealed class CriarUsuarioTests(Infraestrutura infraestrutura)
{
    private const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";
    private const string NovoId = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";

    private static readonly string TokenAdmin =
        TokenTeste.Gerar(AutorId, ["hub.admin", "hub.analista"], nome: "admin.teste@exemplo.com", nomeCompleto: "Admin Teste");

    private static readonly string[] EmailsQueOKeycloakRecusa =
        ["ana souza@exemplo.com", $"{new string('a', 65)}@exemplo.com", "ana.verif@exemplo..com", "ana@-exemplo.com"];

    [Fact]
    public async Task DeveResponder201ComASenhaSemCache_QuandoCriarUsuario()
    {
        using var keycloak = new KeycloakFalso();
        CriacaoAceita(keycloak);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await CriarAsync(host, new { nome = "  Ana  ", sobrenome = " Teste ", email = " ana.teste@exemplo.com ", perfil = "Analista" },
            TokenAdmin, 201);

        resultado.Context.Response.Headers.Location.ToString().ShouldEndWith($"/api/v1/usuarios/{NovoId}");
        resultado.Context.Response.Headers.CacheControl.ToString().ShouldBe("no-store,no-cache");
        resultado.Context.Response.Headers.Pragma.ToString().ShouldBe("no-cache");
        var criado = await resultado.ReadAsJsonAsync<JsonElement>();
        criado.GetProperty("id").GetString().ShouldBe(NovoId);
        criado.GetProperty("perfilAtribuido").GetBoolean().ShouldBeTrue();
        // Os dados chegam aparados ao Keycloak, e a senha devolvida é a mesma gravada como temporária.
        var enviado = JsonDocument.Parse(keycloak.ChamadasAdmin().Single(chamada => chamada.Method == "POST" && chamada.Path.EndsWith("/users")).Body!).RootElement;
        $"{enviado.GetProperty("firstName").GetString()}|{enviado.GetProperty("lastName").GetString()}|{enviado.GetProperty("email").GetString()}"
            .ShouldBe("Ana|Teste|ana.teste@exemplo.com");
        var credencial = enviado.GetProperty("credentials")[0];
        criado.GetProperty("senhaTemporaria").GetString().ShouldBe(credencial.GetProperty("value").GetString());
        credencial.GetProperty("temporary").GetBoolean().ShouldBeTrue();
        keycloak.Escritas().ShouldBe(["POST users", $"POST users/{NovoId}/role-mappings/realm"]);
    }

    [Fact]
    public async Task DeveResponder400PorCampoSemChamarOKeycloak_QuandoOsDadosForemInvalidos()
    {
        using var keycloak = new KeycloakFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await CriarAsync(host, new { nome = "   ", sobrenome = new string('s', 101), email = "ana.teste", perfil = "Analista" },
            TokenAdmin, 400);

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("comum.validacao");
        problema.GetProperty("errors").EnumerateObject().Select(campo => campo.Name).ShouldBe(["nome", "sobrenome", "email"], ignoreOrder: true);
        // E-mails que o Keycloak recusa: espaço, parte local acima de 64, pontos seguidos e domínio inválido.
        foreach (var email in EmailsQueOKeycloakRecusa)
        {
            var recusa = await CriarAsync(host, new { nome = "Ana", sobrenome = "Teste", email, perfil = "Analista" }, TokenAdmin, 400);
            (await recusa.ReadAsJsonAsync<JsonElement>()).GetProperty("errors").EnumerateObject()
                .Select(campo => $"{email}: {campo.Name}").ShouldBe([$"{email}: email"]);
        }
        keycloak.Chamadas().ShouldBeEmpty();
        (await RegistrosAuditoriaTeste.LinhasAsync(host)).ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder409SemCriarOutro_QuandoOEmailJaExistir()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Responder("POST", "users", 409, new { errorMessage = "User exists with same email" });
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await CriarAsync(host, new { nome = "Ana", sobrenome = "Teste", email = "ana.teste@exemplo.com", perfil = "Analista" },
            TokenAdmin, 409);

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("usuarios.email_em_uso");
        problema.GetProperty("detail").GetString().ShouldBe("Já existe um usuário com este e-mail.");
        keycloak.Escritas().ShouldBe(["POST users"]);
        (await RegistrosAuditoriaTeste.LinhasAsync(host))
            .ShouldBe([$"Criar|Falha|{AutorId}|Admin Teste||Ana Teste|ana.teste@exemplo.com||Analista"]);
    }

    // O Keycloak não diz o campo recusado: a mensagem vai sem campo, para o app mostrar no topo do formulário.
    [Fact]
    public async Task DeveResponder400ComAMensagemSemCampo_QuandoOKeycloakRecusarOsDados()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Responder("POST", "users", 400, new { errorMessage = "error-invalid-value" });
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await CriarAsync(host, new { nome = "Ana", sobrenome = "Teste", email = "ana.teste@exemplo.com", perfil = "Analista" },
            TokenAdmin, 400);

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("comum.validacao");
        var erros = problema.GetProperty("errors").EnumerateObject().ToList();
        erros.Select(campo => campo.Name).ShouldBe([""]);
        erros[0].Value.EnumerateArray().Select(mensagem => mensagem.GetString()).ShouldBe(["O Keycloak recusou os dados do usuário."]);
    }

    [Fact]
    public async Task DeveGravarOAutorComSubENome_QuandoCriarUsuario()
    {
        using var keycloak = new KeycloakFalso();
        CriacaoAceita(keycloak);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);
        const string OutroAutorId = "7a8b9c0d-1e2f-4a3b-8c4d-5e6f7a8b9c0d";
        var semNomeCompleto = TokenTeste.Gerar(OutroAutorId, ["hub.admin", "hub.analista"], nome: "outro.admin@exemplo.com");
        var dados = new { nome = "Ana", sobrenome = "Teste", email = "ana.teste@exemplo.com", perfil = "Administrador" };

        await CriarAsync(host, dados, TokenAdmin, 201);
        await CriarAsync(host, dados, semNomeCompleto, 201);

        (await RegistrosAuditoriaTeste.LinhasAsync(host)).ShouldBe(
        [
            $"Criar|Sucesso|{AutorId}|Admin Teste|{NovoId}|Ana Teste|ana.teste@exemplo.com||Administrador",
            $"Criar|Sucesso|{OutroAutorId}|outro.admin@exemplo.com|{NovoId}|Ana Teste|ana.teste@exemplo.com||Administrador",
        ]);
    }

    // O endereço interno da Api (esquema, host e porta) não vai para o navegador pelo Bff.
    [Fact]
    public async Task DeveDevolverLocationRelativo_QuandoCriarUmUsuario()
    {
        using var keycloak = new KeycloakFalso();
        CriacaoAceita(keycloak);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await host.Scenario(cenario =>
        {
            cenario.Post.Json(new { nome = "Ana", sobrenome = "Teste", email = "ana.teste@exemplo.com", perfil = "Analista" })
                .ToUrl("/api/v1/usuarios");
            cenario.WithRequestHeader("Host", "api.interna:5000");
            cenario.WithBearerToken(TokenAdmin);
            cenario.StatusCodeShouldBe(201);
        });

        resultado.Context.Response.Headers.Location.ToString().ShouldBe($"/api/v1/usuarios/{NovoId}");
    }

    // O Keycloak cria o usuário, devolve o endereço dele e aceita o papel.
    private static void CriacaoAceita(KeycloakFalso keycloak)
    {
        keycloak.Responder("POST", "users", 201, location: $"{keycloak.Url}{KeycloakFalso.CaminhoAdmin}users/{NovoId}");
        keycloak.ResponderPapeis();
        keycloak.Responder("POST", $"users/{NovoId}/role-mappings/realm", 204);
    }

    private static Task<IScenarioResult> CriarAsync(IAlbaHost host, object dados, string token, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Post.Json(dados).ToUrl("/api/v1/usuarios");
            cenario.WithBearerToken(token);
            cenario.StatusCodeShouldBe(status);
        });
}
