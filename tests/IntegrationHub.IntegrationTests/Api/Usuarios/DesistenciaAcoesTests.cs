using IntegrationHub.Application.Commands.Usuarios.CriarUsuario;
using IntegrationHub.Application.Commands.Usuarios.DesativarUsuario;
using IntegrationHub.Application.Commands.Usuarios.RedefinirSenhaUsuario;
using IntegrationHub.Application.Commands.Usuarios.TrocarPerfilUsuario;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Usuarios;
using IntegrationHub.Domain.Usuarios;
using Microsoft.Extensions.DependencyInjection;
using Wolverine;

namespace IntegrationHub.IntegrationTests.Api.Usuarios;

// Quem chamou desiste com a ação em andamento, depois que o Keycloak já aceitou a mudança: o resto da ação vai até o fim
// e a auditoria grava o que de fato aconteceu.
public sealed class DesistenciaAcoesTests(Infraestrutura infraestrutura)
{
    private const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";
    private const string AnaId = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string BrunoId = "5f1d7c2a-8e3b-4a6d-9c0f-1b2e3d4c5a6b";
    private const string CarlaId = "9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d";
    private const string NovoId = "3c4d5e6f-7a8b-4c9d-8e0f-1a2b3c4d5e6f";

    private static readonly AutorDto Autor = new(AutorId, "Admin Teste");

    [Fact]
    public async Task DeveTerminarAAcaoEGravarSucesso_QuandoQuemChamouDesistirDepoisDaMudancaNoKeycloak()
    {
        using var keycloak = new KeycloakFalso();
        CancellationTokenSource? desistencia = null;
        keycloak.Cadastrar(
            new UsuarioFalso(AutorId, "Admin", "Teste", "admin.teste@exemplo.com", [KeycloakFalso.PapelAdministrador]),
            new UsuarioFalso(AnaId, "Ana", "Teste", "ana.teste@exemplo.com", [KeycloakFalso.PapelAnalista]),
            new UsuarioFalso(BrunoId, "Bruno", "Souza", "bruno@exemplo.com", [KeycloakFalso.PapelAnalista]),
            new UsuarioFalso(CarlaId, "Carla", "Dias", "carla@exemplo.com", [KeycloakFalso.PapelAnalista]));
        // Em cada ação, a primeira escrita passa e quem chamou desiste durante a seguinte.
        keycloak.Responder("PUT", $"users/{AnaId}", 204);
        keycloak.ResponderDepoisDeAvisar("POST", $"users/{AnaId}/logout", 204, () => desistencia?.Cancel());
        keycloak.Responder("POST", $"users/{BrunoId}/role-mappings/realm", 204);
        keycloak.ResponderDepoisDeAvisar("DELETE", $"users/{BrunoId}/role-mappings/realm", 204, () => desistencia?.Cancel());
        keycloak.Responder("POST", $"users/{BrunoId}/logout", 204);
        keycloak.Responder("PUT", $"users/{CarlaId}/reset-password", 204);
        keycloak.ResponderDepoisDeAvisar("POST", $"users/{CarlaId}/logout", 204, () => desistencia?.Cancel());
        keycloak.Responder("POST", "users", 201, location: $"{keycloak.Url}{KeycloakFalso.CaminhoAdmin}users/{NovoId}");
        keycloak.ResponderDepoisDeAvisar("POST", $"users/{NovoId}/role-mappings/realm", 204, () => desistencia?.Cancel());
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);
        var desistiram = new List<bool>();

        async Task DesistirNoMeioAsync(Func<IMessageBus, CancellationToken, Task> acao)
        {
            using var cancelamento = new CancellationTokenSource();
            desistencia = cancelamento;
            using var escopo = host.Services.CreateScope();
            await acao(escopo.ServiceProvider.GetRequiredService<IMessageBus>(), cancelamento.Token);
            desistiram.Add(cancelamento.IsCancellationRequested);
        }

        await DesistirNoMeioAsync((bus, token) => bus.InvokeAsync(new DesativarUsuarioRequest(AnaId, Autor), token));
        await DesistirNoMeioAsync((bus, token) =>
            bus.InvokeAsync(new TrocarPerfilUsuarioRequest(BrunoId, PerfilUsuario.Administrador, Autor), token));
        await DesistirNoMeioAsync((bus, token) => bus.InvokeAsync<SenhaTemporariaDto>(new RedefinirSenhaUsuarioRequest(CarlaId, Autor), token));
        await DesistirNoMeioAsync((bus, token) => bus.InvokeAsync<UsuarioCriadoDto>(
            new CriarUsuarioRequest("Dora", "Lima", "dora@exemplo.com", PerfilUsuario.Analista, Autor), token));

        desistiram.ShouldBe([true, true, true, true]);
        keycloak.Escritas().ShouldBe(
        [
            $"PUT users/{AnaId}", $"POST users/{AnaId}/logout",
            $"POST users/{BrunoId}/role-mappings/realm", $"DELETE users/{BrunoId}/role-mappings/realm", $"POST users/{BrunoId}/logout",
            $"PUT users/{CarlaId}/reset-password", $"POST users/{CarlaId}/logout",
            "POST users", $"POST users/{NovoId}/role-mappings/realm",
        ]);
        (await RegistrosAuditoriaTeste.LinhasAsync(host)).ShouldBe(
        [
            $"Desativar|Sucesso|{AutorId}|Admin Teste|{AnaId}|Ana Teste|ana.teste@exemplo.com||",
            $"TrocarPerfil|Sucesso|{AutorId}|Admin Teste|{BrunoId}|Bruno Souza|bruno@exemplo.com||Administrador",
            $"RedefinirSenha|Sucesso|{AutorId}|Admin Teste|{CarlaId}|Carla Dias|carla@exemplo.com||",
            $"Criar|Sucesso|{AutorId}|Admin Teste|{NovoId}|Dora Lima|dora@exemplo.com||Analista",
        ]);
    }
}
