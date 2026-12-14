using System.Text.Json;
using Alba;

namespace IntegrationHub.IntegrationTests.Api.Usuarios;

public sealed class SituacaoUsuarioTests(Infraestrutura infraestrutura)
{
    private const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";
    private const string AlvoId = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";

    private static readonly string TokenAdmin = TokenTeste.Gerar(AutorId, ["hub.admin", "hub.analista"], nomeCompleto: "Admin Teste");
    private static readonly UsuarioFalso Autor = new(AutorId, "Admin", "Teste", "admin.teste@exemplo.com", [KeycloakFalso.PapelAdministrador]);

    [Fact]
    public async Task DeveDesativarEncerrarAsSessoesEGravar_QuandoDesativar()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Cadastrar(Autor, new UsuarioFalso(AlvoId, "Ana", "Teste", "ana.teste@exemplo.com", [KeycloakFalso.PapelAnalista]));
        keycloak.Responder("PUT", $"users/{AlvoId}", 204);
        keycloak.Responder("POST", $"users/{AlvoId}/logout", 204);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        await ChamarAsync(host, $"/api/v1/usuarios/{AlvoId}/desativacoes", 204);

        keycloak.Escritas().ShouldBe([$"PUT users/{AlvoId}", $"POST users/{AlvoId}/logout"]);
        CorpoDoPut(keycloak).ShouldBe("""{"enabled":false}""");
        (await RegistrosAuditoriaTeste.LinhasAsync(host))
            .ShouldBe([$"Desativar|Sucesso|{AutorId}|Admin Teste|{AlvoId}|Ana Teste|ana.teste@exemplo.com||"]);
    }

    [Fact]
    public async Task DeveReativarSemTrocarPerfilNemSenha_QuandoReativarUmDesativado()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Cadastrar(Autor, new UsuarioFalso(AlvoId, "Ana", "Teste", "ana.teste@exemplo.com", [KeycloakFalso.PapelAnalista], Ativo: false));
        keycloak.Responder("PUT", $"users/{AlvoId}", 204);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        await ChamarAsync(host, $"/api/v1/usuarios/{AlvoId}/reativacoes", 204);

        // Só o enabled muda: nada de papéis, senha ou sessões.
        keycloak.Escritas().ShouldBe([$"PUT users/{AlvoId}"]);
        CorpoDoPut(keycloak).ShouldBe("""{"enabled":true}""");
        (await RegistrosAuditoriaTeste.LinhasAsync(host))
            .ShouldBe([$"Reativar|Sucesso|{AutorId}|Admin Teste|{AlvoId}|Ana Teste|ana.teste@exemplo.com||"]);
    }

    [Fact]
    public async Task DeveResponder422SemMudarOKeycloak_QuandoODesativadoForQuemFaz()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Cadastrar(Autor, new UsuarioFalso(AlvoId, "Bruno", "Souza", "bruno@exemplo.com", [KeycloakFalso.PapelAdministrador]));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await ChamarAsync(host, $"/api/v1/usuarios/{AutorId}/desativacoes", 422);

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("usuarios.proprio_acesso");
        problema.GetProperty("detail").GetString().ShouldBe("Não é possível alterar o próprio acesso.");
        keycloak.Escritas().ShouldBeEmpty();
        (await RegistrosAuditoriaTeste.LinhasAsync(host))
            .ShouldBe([$"Desativar|Falha|{AutorId}|Admin Teste|{AutorId}|Admin Teste|admin.teste@exemplo.com||"]);
    }

    [Fact]
    public async Task DeveResponder503EGravarFalha_QuandoOKeycloakNaoResponder()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderTudoNaAdminApi(500);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await ChamarAsync(host, $"/api/v1/usuarios/{AlvoId}/desativacoes", 503);

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("usuarios.keycloak_indisponivel");
        problema.GetProperty("detail").GetString().ShouldBe("Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.");
        keycloak.ChamadasAdmin().ShouldNotBeEmpty();
        keycloak.Escritas().ShouldBeEmpty();
        (await RegistrosAuditoriaTeste.LinhasAsync(host)).ShouldBe([$"Desativar|Falha|{AutorId}|Admin Teste|{AlvoId}||||"]);
    }

    private static string CorpoDoPut(KeycloakFalso keycloak) =>
        keycloak.ChamadasAdmin().Single(chamada => chamada.Method == "PUT").Body!;

    private static Task<IScenarioResult> ChamarAsync(IAlbaHost host, string url, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Post.Url(url);
            cenario.WithBearerToken(TokenAdmin);
            cenario.StatusCodeShouldBe(status);
        });
}
