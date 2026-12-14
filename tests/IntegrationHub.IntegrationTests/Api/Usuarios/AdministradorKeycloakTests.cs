using System.Text.Json;
using Alba;

namespace IntegrationHub.IntegrationTests.Api.Usuarios;

// Quem tem papel efetivo do client realm-management (direto, por grupo ou por papel composto) administra o Keycloak: o
// hub mostra, mas não altera.
public sealed class AdministradorKeycloakTests(Infraestrutura infraestrutura)
{
    private const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";
    private const string AlvoId = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string Alvo = $"{AlvoId}|Olga Operadora|olga@exemplo.com";

    private static readonly string TokenAdmin = TokenTeste.Gerar(AutorId, ["hub.admin", "hub.analista"], nomeCompleto: "Admin Teste");

    // Por grupo, os papéis diretos do alvo não trazem o realm-management: só os efetivos mostram.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeveRecusarCom422SemMudarNada_QuandoOAlvoForAdministradorDoKeycloak(bool porGrupo)
    {
        string[] papeisAdministracao = ["manage-users", "view-realm"];
        using var keycloak = new KeycloakFalso();
        keycloak.Cadastrar(
            new UsuarioFalso(AutorId, "Admin", "Teste", "admin.teste@exemplo.com", [KeycloakFalso.PapelAdministrador]),
            new UsuarioFalso(AlvoId, "Olga", "Operadora", "olga@exemplo.com", [KeycloakFalso.PapelAnalista],
                PapeisRealmManagement: porGrupo ? null : papeisAdministracao,
                PapeisRealmManagementPorGrupo: porGrupo ? papeisAdministracao : null));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultados = new List<string>
        {
            await RecusaAsync(host, "PUT", $"/api/v1/usuarios/{AlvoId}", new { nome = "Olga", sobrenome = "Operadora", email = "olga.nova@exemplo.com" }),
            await RecusaAsync(host, "PUT", $"/api/v1/usuarios/{AlvoId}/perfil", new { perfil = "Administrador" }),
            await RecusaAsync(host, "POST", $"/api/v1/usuarios/{AlvoId}/desativacoes", null),
            await RecusaAsync(host, "POST", $"/api/v1/usuarios/{AlvoId}/reativacoes", null),
            await RecusaAsync(host, "POST", $"/api/v1/usuarios/{AlvoId}/senhas-temporarias", null),
            await RecusaAsync(host, "DELETE", $"/api/v1/usuarios/{AlvoId}", null),
        };

        var recusa = "422|usuarios.administrador_keycloak|Não é possível alterar um administrador do Keycloak pelo hub.";
        resultados.ShouldBe(
        [
            $"PUT /api/v1/usuarios/{AlvoId}: {recusa}",
            $"PUT /api/v1/usuarios/{AlvoId}/perfil: {recusa}",
            $"POST /api/v1/usuarios/{AlvoId}/desativacoes: {recusa}",
            $"POST /api/v1/usuarios/{AlvoId}/reativacoes: {recusa}",
            $"POST /api/v1/usuarios/{AlvoId}/senhas-temporarias: {recusa}",
            $"DELETE /api/v1/usuarios/{AlvoId}: {recusa}",
        ]);
        keycloak.Escritas().ShouldBeEmpty();
        (await RegistrosAuditoriaTeste.LinhasAsync(host)).ShouldBe(
        [
            $"Editar|Falha|{AutorId}|Admin Teste|{Alvo}|email|",
            $"TrocarPerfil|Falha|{AutorId}|Admin Teste|{Alvo}||Administrador",
            $"Desativar|Falha|{AutorId}|Admin Teste|{Alvo}||",
            $"Reativar|Falha|{AutorId}|Admin Teste|{Alvo}||",
            $"RedefinirSenha|Falha|{AutorId}|Admin Teste|{Alvo}||",
            $"Excluir|Falha|{AutorId}|Admin Teste|{Alvo}||",
        ]);

        // O detalhe continua aberto ao hub.admin e diz que o usuário é administrador do Keycloak.
        var detalhe = await host.Scenario(cenario =>
        {
            cenario.Get.Url($"/api/v1/usuarios/{AlvoId}");
            cenario.WithBearerToken(TokenAdmin);
            cenario.StatusCodeShouldBe(200);
        });
        (await detalhe.ReadAsJsonAsync<JsonElement>()).GetProperty("administradorKeycloak").GetBoolean().ShouldBeTrue();
    }

    // Sem achar o client realm-management, nenhuma ação passa como se o alvo não administrasse o Keycloak.
    [Fact]
    public async Task DeveFalharSemMudarNada_QuandoNaoAcharOClientRealmManagement()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Cadastrar(
            new UsuarioFalso(AutorId, "Admin", "Teste", "admin.teste@exemplo.com", [KeycloakFalso.PapelAdministrador]),
            new UsuarioFalso(AlvoId, "Olga", "Operadora", "olga@exemplo.com", [KeycloakFalso.PapelAnalista]));
        keycloak.TirarOClientAdministracaoDaContaDeServico();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var resultados = new List<string>
        {
            await RecusaAsync(host, "PUT", $"/api/v1/usuarios/{AlvoId}", new { nome = "Olga", sobrenome = "Operadora", email = "olga.nova@exemplo.com" }),
            await RecusaAsync(host, "PUT", $"/api/v1/usuarios/{AlvoId}/perfil", new { perfil = "Administrador" }),
            await RecusaAsync(host, "POST", $"/api/v1/usuarios/{AlvoId}/desativacoes", null),
            await RecusaAsync(host, "POST", $"/api/v1/usuarios/{AlvoId}/reativacoes", null),
            await RecusaAsync(host, "POST", $"/api/v1/usuarios/{AlvoId}/senhas-temporarias", null),
            await RecusaAsync(host, "DELETE", $"/api/v1/usuarios/{AlvoId}", null),
        };

        resultados.ShouldBe(
        [
            $"PUT /api/v1/usuarios/{AlvoId}: 500",
            $"PUT /api/v1/usuarios/{AlvoId}/perfil: 500",
            $"POST /api/v1/usuarios/{AlvoId}/desativacoes: 500",
            $"POST /api/v1/usuarios/{AlvoId}/reativacoes: 500",
            $"POST /api/v1/usuarios/{AlvoId}/senhas-temporarias: 500",
            $"DELETE /api/v1/usuarios/{AlvoId}: 500",
        ]);
        keycloak.Escritas().ShouldBeEmpty();
        (await RegistrosAuditoriaTeste.LinhasAsync(host)).ShouldBe(
        [
            $"Editar|Falha|{AutorId}|Admin Teste|{AlvoId}||||",
            $"TrocarPerfil|Falha|{AutorId}|Admin Teste|{AlvoId}||||Administrador",
            $"Desativar|Falha|{AutorId}|Admin Teste|{AlvoId}||||",
            $"Reativar|Falha|{AutorId}|Admin Teste|{AlvoId}||||",
            $"RedefinirSenha|Falha|{AutorId}|Admin Teste|{AlvoId}||||",
            $"Excluir|Falha|{AutorId}|Admin Teste|{AlvoId}||||",
        ]);
    }

    private static async Task<string> RecusaAsync(IAlbaHost host, string metodo, string url, object? corpo)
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
        var status = resultado.Context.Response.StatusCode;
        if (status != 422)
            return $"{metodo} {url}: {status}";

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        return $"{metodo} {url}: {status}|{problema.GetProperty("codigo").GetString()}|{problema.GetProperty("detail").GetString()}";
    }
}
