using System.Text.Json;
using Alba;

namespace IntegrationHub.IntegrationTests.Api.Usuarios;

public sealed class TrocarPerfilUsuarioTests(Infraestrutura infraestrutura)
{
    private const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";
    private const string AlvoId = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";

    private static readonly string TokenAdmin = TokenTeste.Gerar(AutorId, ["hub.admin", "hub.analista"], nomeCompleto: "Admin Teste");
    private static readonly UsuarioFalso Autor = new(AutorId, "Admin", "Teste", "admin.teste@exemplo.com", [KeycloakFalso.PapelAdministrador]);

    [Fact]
    public async Task DeveDeixarSoOPapelNovoEncerrarAsSessoesEGravar_QuandoTrocarOPerfil()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Cadastrar(Autor, new UsuarioFalso(AlvoId, "Ana", "Teste", "ana.teste@exemplo.com", [KeycloakFalso.PapelAnalista]));
        keycloak.Responder("POST", $"users/{AlvoId}/role-mappings/realm", 204);
        keycloak.Responder("DELETE", $"users/{AlvoId}/role-mappings/realm", 204);
        keycloak.Responder("POST", $"users/{AlvoId}/logout", 204);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        await TrocarAsync(host, AlvoId, "Administrador", 204);

        keycloak.Escritas().ShouldBe(
        [
            $"POST users/{AlvoId}/role-mappings/realm",
            $"DELETE users/{AlvoId}/role-mappings/realm",
            $"POST users/{AlvoId}/logout",
        ]);
        PapeisDoCorpo("POST", keycloak).ShouldBe(["id-hub.admin|hub.admin"]);
        PapeisDoCorpo("DELETE", keycloak).ShouldBe(["id-hub.analista|hub.analista"]);
        (await RegistrosAuditoriaTeste.LinhasAsync(host))
            .ShouldBe([$"TrocarPerfil|Sucesso|{AutorId}|Admin Teste|{AlvoId}|Ana Teste|ana.teste@exemplo.com||Administrador"]);
    }

    [Fact]
    public async Task DeveResponder422SemTrocar_QuandoTirarOUltimoAdministradorAtivo()
    {
        using var keycloak = new KeycloakFalso();
        // O alvo é o único administrador ativo; quem faz não tem o papel direto no realm.
        keycloak.Cadastrar(
            new UsuarioFalso(AutorId, "Admin", "Teste", "admin.teste@exemplo.com", [KeycloakFalso.PapelAnalista]),
            new UsuarioFalso(AlvoId, "Bruno", "Souza", "bruno@exemplo.com", [KeycloakFalso.PapelAdministrador]));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await TrocarAsync(host, AlvoId, "Analista", 422);

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("usuarios.sem_administrador_ativo");
        problema.GetProperty("detail").GetString().ShouldBe("Não é possível: o hub ficaria sem administrador ativo.");
        keycloak.Escritas().ShouldBeEmpty();
        (await RegistrosAuditoriaTeste.LinhasAsync(host))
            .ShouldBe([$"TrocarPerfil|Falha|{AutorId}|Admin Teste|{AlvoId}|Bruno Souza|bruno@exemplo.com||Analista"]);
    }

    [Fact]
    public async Task DeveResponder422SemTrocar_QuandoOAlvoForQuemFaz()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Cadastrar(Autor, new UsuarioFalso(AlvoId, "Bruno", "Souza", "bruno@exemplo.com", [KeycloakFalso.PapelAdministrador]));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultado = await TrocarAsync(host, AutorId, "Analista", 422);

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("usuarios.proprio_acesso");
        problema.GetProperty("detail").GetString().ShouldBe("Não é possível alterar o próprio acesso.");
        keycloak.Escritas().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder400SemChamarOKeycloak_QuandoOPerfilNaoForAnalistaNemAdministrador()
    {
        using var keycloak = new KeycloakFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var semPerfil = await TrocarAsync(host, AlvoId, "SemPerfil", 400);
        var desconhecido = await TrocarAsync(host, AlvoId, "Gerente", 400);

        var problema = await semPerfil.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("comum.validacao");
        problema.GetProperty("errors").GetProperty("perfil")[0].GetString().ShouldBe("Escolha o perfil Analista ou Administrador.");
        (await desconhecido.ReadAsJsonAsync<JsonElement>()).GetProperty("codigo").GetString().ShouldBe("comum.validacao");
        keycloak.Chamadas().ShouldBeEmpty();
    }

    private static List<string> PapeisDoCorpo(string metodo, KeycloakFalso keycloak) =>
        JsonDocument.Parse(keycloak.ChamadasAdmin().Single(chamada => chamada.Method == metodo && chamada.Path.EndsWith("/role-mappings/realm")).Body!)
            .RootElement.EnumerateArray()
            .Select(papel => $"{papel.GetProperty("id").GetString()}|{papel.GetProperty("name").GetString()}")
            .ToList();

    private static Task<IScenarioResult> TrocarAsync(IAlbaHost host, string id, string perfil, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Put.Json(new { perfil }).ToUrl($"/api/v1/usuarios/{id}/perfil");
            cenario.WithBearerToken(TokenAdmin);
            cenario.StatusCodeShouldBe(status);
        });
}
