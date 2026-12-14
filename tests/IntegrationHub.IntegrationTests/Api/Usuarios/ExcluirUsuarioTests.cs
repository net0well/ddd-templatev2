using System.Text.Json;
using Alba;

namespace IntegrationHub.IntegrationTests.Api.Usuarios;

public sealed class ExcluirUsuarioTests(Infraestrutura infraestrutura)
{
    private const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";
    private const string AlvoId = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";

    private static readonly string TokenAdmin = TokenTeste.Gerar(AutorId, ["hub.admin", "hub.analista"], nomeCompleto: "Admin Teste");

    [Fact]
    public async Task DeveExcluirEGuardarNomeEEmailNaAuditoria_QuandoExcluir()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Cadastrar(
            new UsuarioFalso(AutorId, "Admin", "Teste", "admin.teste@exemplo.com", [KeycloakFalso.PapelAdministrador]),
            new UsuarioFalso(AlvoId, "Ana", "Teste", "ana.teste@exemplo.com", [KeycloakFalso.PapelAnalista]));
        keycloak.Responder("DELETE", $"users/{AlvoId}", 204);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        await ExcluirAsync(host, 204);

        keycloak.Escritas().ShouldBe([$"DELETE users/{AlvoId}"]);
        (await RegistrosAuditoriaTeste.LinhasAsync(host))
            .ShouldBe([$"Excluir|Sucesso|{AutorId}|Admin Teste|{AlvoId}|Ana Teste|ana.teste@exemplo.com||"]);
    }

    [Fact]
    public async Task DeveResponder422SemExcluir_QuandoForOUltimoAdministradorAtivo()
    {
        using var keycloak = new KeycloakFalso();
        // O alvo é o único administrador ativo; quem faz não tem o papel direto no realm.
        keycloak.Cadastrar(
            new UsuarioFalso(AutorId, "Admin", "Teste", "admin.teste@exemplo.com", [KeycloakFalso.PapelAnalista]),
            new UsuarioFalso(AlvoId, "Bruno", "Souza", "bruno@exemplo.com", [KeycloakFalso.PapelAdministrador]));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await ExcluirAsync(host, 422);

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("usuarios.sem_administrador_ativo");
        problema.GetProperty("detail").GetString().ShouldBe("Não é possível: o hub ficaria sem administrador ativo.");
        keycloak.Escritas().ShouldBeEmpty();
        (await RegistrosAuditoriaTeste.LinhasAsync(host))
            .ShouldBe([$"Excluir|Falha|{AutorId}|Admin Teste|{AlvoId}|Bruno Souza|bruno@exemplo.com||"]);
    }

    [Fact]
    public async Task DeveResponder404SemExcluir_QuandoOUsuarioNaoExistir()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Responder("GET", $"users/{AlvoId}", 404);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await ExcluirAsync(host, 404);

        (await resultado.ReadAsJsonAsync<JsonElement>()).GetProperty("codigo").GetString().ShouldBe("usuarios.usuario_nao_encontrado");
        keycloak.Escritas().ShouldBeEmpty();
        (await RegistrosAuditoriaTeste.LinhasAsync(host)).ShouldBe([$"Excluir|Falha|{AutorId}|Admin Teste|{AlvoId}||||"]);
    }

    private static Task<IScenarioResult> ExcluirAsync(IAlbaHost host, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Delete.Url($"/api/v1/usuarios/{AlvoId}");
            cenario.WithBearerToken(TokenAdmin);
            cenario.StatusCodeShouldBe(status);
        });
}
