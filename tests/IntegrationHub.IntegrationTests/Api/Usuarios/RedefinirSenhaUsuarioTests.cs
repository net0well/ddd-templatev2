using System.Text.Json;
using Alba;

namespace IntegrationHub.IntegrationTests.Api.Usuarios;

public sealed class RedefinirSenhaUsuarioTests(Infraestrutura infraestrutura)
{
    private const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";
    private const string AlvoId = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";

    private static readonly string TokenAdmin = TokenTeste.Gerar(AutorId, ["hub.admin", "hub.analista"], nomeCompleto: "Admin Teste");

    [Fact]
    public async Task DeveGravarASenhaTemporariaEncerrarAsSessoesEDevolverASenha_QuandoRedefinir()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Cadastrar(new UsuarioFalso(AlvoId, "Ana", "Teste", "ana.teste@exemplo.com", [KeycloakFalso.PapelAnalista]));
        keycloak.Responder("PUT", $"users/{AlvoId}/reset-password", 204);
        keycloak.Responder("POST", $"users/{AlvoId}/logout", 204);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await RedefinirAsync(host, AlvoId, 200);

        resultado.Context.Response.Headers.CacheControl.ToString().ShouldBe("no-store,no-cache");
        resultado.Context.Response.Headers.Pragma.ToString().ShouldBe("no-cache");
        keycloak.Escritas().ShouldBe([$"PUT users/{AlvoId}/reset-password", $"POST users/{AlvoId}/logout"]);
        var credencial = JsonDocument.Parse(keycloak.ChamadasAdmin().Single(chamada => chamada.Method == "PUT").Body!).RootElement;
        credencial.GetProperty("type").GetString().ShouldBe("password");
        credencial.GetProperty("temporary").GetBoolean().ShouldBeTrue();
        var senha = (await resultado.ReadAsJsonAsync<JsonElement>()).GetProperty("senhaTemporaria").GetString();
        senha.ShouldNotBeNullOrEmpty();
        senha.ShouldBe(credencial.GetProperty("value").GetString());
        (await RegistrosAuditoriaTeste.LinhasAsync(host))
            .ShouldBe([$"RedefinirSenha|Sucesso|{AutorId}|Admin Teste|{AlvoId}|Ana Teste|ana.teste@exemplo.com||"]);
    }

    [Fact]
    public async Task DeveResponder404SemRedefinir_QuandoOUsuarioNaoExistir()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Responder("GET", $"users/{AlvoId}", 404);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await RedefinirAsync(host, AlvoId, 404);

        (await resultado.ReadAsJsonAsync<JsonElement>()).GetProperty("codigo").GetString().ShouldBe("usuarios.usuario_nao_encontrado");
        keycloak.Escritas().ShouldBeEmpty();
        (await RegistrosAuditoriaTeste.LinhasAsync(host)).ShouldBe([$"RedefinirSenha|Falha|{AutorId}|Admin Teste|{AlvoId}||||"]);
    }

    private static Task<IScenarioResult> RedefinirAsync(IAlbaHost host, string id, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Post.Url($"/api/v1/usuarios/{id}/senhas-temporarias");
            cenario.WithBearerToken(TokenAdmin);
            cenario.StatusCodeShouldBe(status);
        });
}
