using System.Text.Json;
using Alba;
using IntegrationHub.Application.Commands.Usuarios.CriarUsuario;
using IntegrationHub.Application.Commands.Usuarios.RedefinirSenhaUsuario;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace IntegrationHub.IntegrationTests.Api.Usuarios;

// A senha temporária, o nome e o e-mail usados não aparecem no log nem na auditoria (a senha), também quando a ação falha.
public sealed class ProtecaoSenhaTests(Infraestrutura infraestrutura)
{
    private const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";
    private const string NovoId = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string OutroId = "1c2d3e4f-5a6b-4c7d-8e9f-0a1b2c3d4e5f";
    private const string NomeAutor = "Administradora Reservada";
    private const string Nome = "Valentina";
    private const string Sobrenome = "Protegida";
    private const string Email = "valentina.protegida@exemplo.com";

    private static readonly string TokenAdmin = TokenTeste.Gerar(AutorId, ["hub.admin", "hub.analista"], nomeCompleto: NomeAutor);

    [Fact]
    public async Task DeveNaoGuardarASenhaNaAuditoria_QuandoCriarERedefinir()
    {
        using var keycloak = KeycloakQueCriaERedefine();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);

        var senhas = await CriarERedefinirAsync(host);

        (await RegistrosAuditoriaTeste.LinhasAsync(host)).Select(linha => string.Join('|', linha.Split('|')[..2]))
            .ShouldBe(["Criar|Sucesso", "RedefinirSenha|Sucesso"]);
        var auditoria = await RegistrosAuditoriaTeste.TextoDeTodasAsColunasAsync(host);
        auditoria.ShouldContain(Email);
        senhas.ShouldAllBe(senha => !auditoria.Contains(senha));
    }

    [Fact]
    public async Task DeveNaoEscreverSenhaEmailNemNomeNosLogs_QuandoCriarERedefinir()
    {
        var coletor = new ColetorLogs();
        using var keycloak = KeycloakQueCriaERedefine();
        // Na criação, o e-mail já existe; na redefinição de outro usuário, o Keycloak está fora.
        using var keycloakComFalhas = new KeycloakFalso();
        keycloakComFalhas.Responder("POST", "users", 409, new { errorMessage = "User exists with same email" });
        keycloakComFalhas.Responder("GET", $"users/{OutroId}", 500);

        string[] senhas;
        await using (var host = await IniciarComLogsAsync(keycloak, coletor))
            senhas = await CriarERedefinirAsync(host);
        await using (var hostComFalhas = await IniciarComLogsAsync(keycloakComFalhas, coletor))
        {
            await CriarAsync(hostComFalhas, 409);
            await RedefinirAsync(hostComFalhas, OutroId, 503);
        }

        string[] proibidos = [.. senhas, Nome, Sobrenome, Email, NomeAutor];
        // As falhas foram registradas: o Wolverine escreve o pedido que falhou, e o 503 vira Warning.
        coletor.Registros.ShouldContain(registro => registro.Contains($"Invocation of {nameof(CriarUsuarioRequest)}"));
        coletor.Registros.ShouldContain(registro => registro.Contains($"Invocation of {nameof(RedefinirSenhaUsuarioRequest)}"));
        coletor.Registros.ShouldContain(registro => registro.Contains("Sistema externo indisponível ao atender a requisição."));
        coletor.Registros.Where(registro => proibidos.Any(registro.Contains)).ShouldBeEmpty();
    }

    private Task<IAlbaHost> IniciarComLogsAsync(KeycloakFalso keycloak, ColetorLogs coletor) =>
        AppTeste.IniciarAsync(infraestrutura, builder =>
        {
            keycloak.Configurar(builder);
            builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore", "Information");
            builder.UseSetting("Logging:LogLevel:System.Net.Http", "Information");
            builder.ConfigureLogging(logging => logging.AddProvider(coletor));
        });

    // O Keycloak cria o usuário, dá o papel, mostra o usuário criado e aceita a senha nova.
    private static KeycloakFalso KeycloakQueCriaERedefine()
    {
        var keycloak = new KeycloakFalso();
        keycloak.Responder("POST", "users", 201, location: $"{keycloak.Url}{KeycloakFalso.CaminhoAdmin}users/{NovoId}");
        keycloak.Responder("POST", $"users/{NovoId}/role-mappings/realm", 204);
        keycloak.Cadastrar(new UsuarioFalso(NovoId, Nome, Sobrenome, Email, [KeycloakFalso.PapelAnalista], AcoesPendentes: ["UPDATE_PASSWORD"]));
        keycloak.Responder("PUT", $"users/{NovoId}/reset-password", 204);
        keycloak.Responder("POST", $"users/{NovoId}/logout", 204);

        return keycloak;
    }

    // As duas senhas temporárias que a Api devolveu.
    private static async Task<string[]> CriarERedefinirAsync(IAlbaHost host)
    {
        var criado = await (await CriarAsync(host, 201)).ReadAsJsonAsync<JsonElement>();
        var redefinida = await (await RedefinirAsync(host, NovoId, 200)).ReadAsJsonAsync<JsonElement>();

        return [criado.GetProperty("senhaTemporaria").GetString()!, redefinida.GetProperty("senhaTemporaria").GetString()!];
    }

    private static Task<IScenarioResult> CriarAsync(IAlbaHost host, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Post.Json(new { nome = Nome, sobrenome = Sobrenome, email = Email, perfil = "Analista" }).ToUrl("/api/v1/usuarios");
            cenario.WithBearerToken(TokenAdmin);
            cenario.StatusCodeShouldBe(status);
        });

    private static Task<IScenarioResult> RedefinirAsync(IAlbaHost host, string id, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Post.Url($"/api/v1/usuarios/{id}/senhas-temporarias");
            cenario.WithBearerToken(TokenAdmin);
            cenario.StatusCodeShouldBe(status);
        });
}
