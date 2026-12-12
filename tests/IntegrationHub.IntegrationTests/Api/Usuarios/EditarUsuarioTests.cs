using System.Text.Json;
using Alba;

namespace IntegrationHub.IntegrationTests.Api.Usuarios;

public sealed class EditarUsuarioTests(Infraestrutura infraestrutura)
{
    private const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";
    private const string AlvoId = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";

    private static readonly string TokenAdmin = TokenTeste.Gerar(AutorId, ["hub.admin", "hub.analista"], nomeCompleto: "Admin Teste");
    private static readonly UsuarioFalso Ana = new(AlvoId, "Ana", "Teste", "ana.teste@exemplo.com", [KeycloakFalso.PapelAnalista]);
    private static readonly string[] EmailsQueOKeycloakRecusa =
        ["ana souza@exemplo.com", $"{new string('a', 65)}@exemplo.com", "ana.verif@exemplo..com", "ana@-exemplo.com"];

    [Fact]
    public async Task DeveGravarNomeSobrenomeEEmail_QuandoEditar()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Cadastrar(Ana);
        keycloak.Responder("PUT", $"users/{AlvoId}", 204);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        await EditarAsync(host, new { nome = " Ana Maria ", sobrenome = "Teste", email = "ana.maria@exemplo.com" }, 204);

        keycloak.Escritas().ShouldBe([$"PUT users/{AlvoId}"]);
        var enviado = JsonDocument.Parse(keycloak.ChamadasAdmin().Single(chamada => chamada.Method == "PUT").Body!).RootElement;
        $"{enviado.GetProperty("firstName").GetString()}|{enviado.GetProperty("lastName").GetString()}|{enviado.GetProperty("email").GetString()}"
            .ShouldBe("Ana Maria|Teste|ana.maria@exemplo.com");
        // O alvo fica como estava antes, e só os nomes dos campos que mudaram vão para o registro.
        (await RegistrosAuditoriaTeste.LinhasAsync(host))
            .ShouldBe([$"Editar|Sucesso|{AutorId}|Admin Teste|{AlvoId}|Ana Teste|ana.teste@exemplo.com|nome,email|"]);
    }

    [Fact]
    public async Task DeveResponder400PorCampoSemChamarOKeycloak_QuandoOsDadosForemInvalidos()
    {
        using var keycloak = new KeycloakFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await EditarAsync(host, new { nome = new string('n', 101), sobrenome = "", email = $"{new string('a', 250)}@exemplo.com" }, 400);

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("comum.validacao");
        problema.GetProperty("errors").EnumerateObject().Select(campo => campo.Name).ShouldBe(["nome", "sobrenome", "email"], ignoreOrder: true);
        // E-mails que o Keycloak recusa: espaço, parte local acima de 64, pontos seguidos e domínio inválido.
        foreach (var email in EmailsQueOKeycloakRecusa)
        {
            var recusa = await EditarAsync(host, new { nome = "Ana", sobrenome = "Teste", email }, 400);
            (await recusa.ReadAsJsonAsync<JsonElement>()).GetProperty("errors").EnumerateObject()
                .Select(campo => $"{email}: {campo.Name}").ShouldBe([$"{email}: email"]);
        }
        keycloak.Chamadas().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder409_QuandoOEmailForDeOutroUsuario()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Cadastrar(Ana);
        keycloak.Responder("PUT", $"users/{AlvoId}", 409, new { errorMessage = "User exists with same email" });
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await EditarAsync(host, new { nome = "Ana", sobrenome = "Teste", email = "bruno@exemplo.com" }, 409);

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("usuarios.email_em_uso");
        problema.GetProperty("detail").GetString().ShouldBe("Já existe um usuário com este e-mail.");
        (await RegistrosAuditoriaTeste.LinhasAsync(host))
            .ShouldBe([$"Editar|Falha|{AutorId}|Admin Teste|{AlvoId}|Ana Teste|ana.teste@exemplo.com|email|"]);
    }

    [Fact]
    public async Task DeveResponder404SemEditar_QuandoOUsuarioNaoExistir()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Responder("GET", $"users/{AlvoId}", 404);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await EditarAsync(host, new { nome = "Ana", sobrenome = "Teste", email = "ana.teste@exemplo.com" }, 404);

        (await resultado.ReadAsJsonAsync<JsonElement>()).GetProperty("codigo").GetString().ShouldBe("usuarios.usuario_nao_encontrado");
        keycloak.Escritas().ShouldBeEmpty();
        (await RegistrosAuditoriaTeste.LinhasAsync(host)).ShouldBe([$"Editar|Falha|{AutorId}|Admin Teste|{AlvoId}||||"]);
    }

    private static Task<IScenarioResult> EditarAsync(IAlbaHost host, object dados, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Put.Json(dados).ToUrl($"/api/v1/usuarios/{AlvoId}");
            cenario.WithBearerToken(TokenAdmin);
            cenario.StatusCodeShouldBe(status);
        });
}
