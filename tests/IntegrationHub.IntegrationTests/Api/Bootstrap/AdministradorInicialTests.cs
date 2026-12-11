using System.Text.Json;
using Alba;
using IntegrationHub.Api.Bootstrap;
using IntegrationHub.IntegrationTests.Api.Usuarios;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace IntegrationHub.IntegrationTests.Api.Bootstrap;

public sealed class AdministradorInicialTests(Infraestrutura infraestrutura)
{
    private const string Email = "primeiro.admin@exemplo.com";
    private const string Senha = "Senha-Temporaria-De-Teste-9";
    private const string NovoId = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string OutroAdminId = "9d8c7b6a-5f4e-4d3c-8b2a-1f0e9d8c7b6a";
    private const string CategoriaDoKeycloakFora = "IntegrationHub.Identity.Http.KeycloakIndisponivelHandler | ";

    [Fact]
    public async Task DeveCriarOAdministradorNaSubida_QuandoNaoHouverAdministradorAtivo()
    {
        var logs = new ColetorLogs();
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderPapeis();
        keycloak.ResponderLista(null);
        keycloak.Responder("POST", "users", 201, location: $"{keycloak.Url}{KeycloakFalso.CaminhoAdmin}users/{NovoId}");
        keycloak.Responder("POST", $"users/{NovoId}/role-mappings/realm", 204);
        await using var host = await IniciarAsync(keycloak, logs, Email, Senha);

        await EsperarOAdministradorInicialAsync(host);

        var enviado = JsonDocument.Parse(keycloak.ChamadasAdmin().Single(chamada => chamada.Method == "POST" && chamada.Path.EndsWith("/users")).Body!).RootElement;
        enviado.GetProperty("email").GetString().ShouldBe(Email);
        enviado.GetProperty("enabled").GetBoolean().ShouldBeTrue();
        var credencial = enviado.GetProperty("credentials").EnumerateArray().ShouldHaveSingleItem();
        credencial.GetProperty("value").GetString().ShouldBe(Senha);
        credencial.GetProperty("temporary").GetBoolean().ShouldBeTrue();
        keycloak.Escritas().ShouldBe(["POST users", $"POST users/{NovoId}/role-mappings/realm"]);
        (await RegistrosAuditoriaTeste.LinhasAsync(host)).ShouldBe([$"Criar|Sucesso||Sistema (subida)|{NovoId}||{Email}||Administrador"]);
        logs.Registros.ShouldContain(registro => registro.Contains($"Administrador inicial criado (id {NovoId})."));
        logs.Registros.Where(registro => registro.Contains(Email) || registro.Contains(Senha)).ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveSubirComOAviso_QuandoFaltarAConfiguracao()
    {
        var logs = new ColetorLogs();
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderPapeis();
        await using var host = await IniciarAsync(keycloak, logs, email: "", senha: "");

        await EsperarOAdministradorInicialAsync(host);

        await host.Scenario(cenario =>
        {
            cenario.Get.Url("/alive");
            cenario.StatusCodeShouldBe(200);
        });
        foreach (var chave in new[] { "Bootstrap:EmailAdministrador", "Bootstrap:SenhaTemporaria" })
            logs.Registros.Count(registro => registro.Contains(
                $"Nenhum hub.admin ativo e a configuração {chave} está vazia: o administrador inicial não foi criado.")).ShouldBe(1);
        keycloak.Escritas().ShouldBeEmpty();
        (await RegistrosAuditoriaTeste.LinhasAsync(host)).ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveReativarOAdministradorDaConfiguracao_QuandoORealmFicarSemAdministradorAtivo()
    {
        using var keycloak = new KeycloakFalso();
        var daConfiguracao = new UsuarioFalso(NovoId, "Primeiro", "Admin", Email, [KeycloakFalso.PapelAdministrador], Ativo: false);
        var outro = new UsuarioFalso(OutroAdminId, "Bruno", "Souza", "bruno@exemplo.com", [KeycloakFalso.PapelAdministrador], Ativo: false);
        keycloak.ResponderLista(null, daConfiguracao);
        keycloak.ResponderPapeis(daConfiguracao, outro);
        keycloak.ResponderUsuario(daConfiguracao);
        keycloak.Responder("PUT", $"users/{NovoId}", 204);
        await using var host = await IniciarAsync(keycloak, new ColetorLogs(), Email, Senha);

        await EsperarOAdministradorInicialAsync(host);

        // Só volta o acesso: nada de papel novo, senha ou o outro administrador.
        keycloak.Escritas().ShouldBe([$"PUT users/{NovoId}"]);
        keycloak.ChamadasAdmin().Single(chamada => chamada.Method == "PUT").Body.ShouldBe("""{"enabled":true}""");
        (await RegistrosAuditoriaTeste.LinhasAsync(host))
            .ShouldBe([$"Reativar|Sucesso||Sistema (subida)|{NovoId}|Primeiro Admin|{Email}||"]);
    }

    [Fact]
    public async Task DeveSeguirNoArComOAviso_QuandoOKeycloakNaoResponderNaSubida()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var logs = new ColetorLogs();
        var relogio = new FakeTimeProvider(TimeProvider.System.GetUtcNow());
        using var keycloakFora = WireMockServer.Start();
        keycloakFora.Given(Request.Create().WithPath("/*").UsingAnyMethod()).RespondWith(Response.Create().WithStatusCode(500));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseSetting("Identidade:Keycloak:UrlBase", keycloakFora.Url);
            Configurar(builder, logs, Email, Senha);
            // As esperas entre as tentativas correm pelo relógio falso.
            builder.ConfigureTestServices(services => services.AddHostedService(provedor =>
                ActivatorUtilities.CreateInstance<AdministradorInicialHostedService>(provedor, relogio)));
        });
        var execucao = Execucao(host);

        // Cada tentativa deixa um aviso do Keycloak fora; guarda a hora do relógio falso em que cada uma foi vista.
        var inicio = relogio.GetUtcNow();
        var tentativas = new List<TimeSpan>();
        void RegistrarTentativas()
        {
            var vistas = logs.Registros.Count(registro => registro.StartsWith(CategoriaDoKeycloakFora, StringComparison.Ordinal));
            while (tentativas.Count < vistas)
                tentativas.Add(relogio.GetUtcNow() - inicio);
        }

        for (var passo = 0; !execucao.IsCompleted; passo++)
        {
            passo.ShouldBeLessThan(2000, "O administrador inicial não terminou as tentativas.");
            RegistrarTentativas();
            relogio.Advance(TimeSpan.FromMilliseconds(250));
            await Task.WhenAny(execucao, Task.Delay(15, cancellationToken));
        }
        RegistrarTentativas();

        // Cinco tentativas, com cerca de 2, 4, 8 e 16 segundos entre elas (a hora de cada uma é vista a cada passo de 250 ms).
        tentativas.Count.ShouldBe(5);
        var esperas = tentativas.Zip(tentativas.Skip(1), (antes, depois) => depois - antes).ToList();
        esperas.Select((espera, indice) => (espera, indice)).ShouldAllBe(par =>
            par.espera > TimeSpan.FromSeconds(2 << par.indice) - TimeSpan.FromMilliseconds(500)
            && par.espera < TimeSpan.FromSeconds(4 << par.indice));
        logs.Registros.Count(registro => registro.Contains(
            "O administrador inicial não foi garantido na subida (ServiceUnavailableException); a subida seguinte tenta de novo.")).ShouldBe(1);
        await host.Scenario(cenario =>
        {
            cenario.Get.Url("/alive");
            cenario.StatusCodeShouldBe(200);
        });
    }

    private Task<IAlbaHost> IniciarAsync(KeycloakFalso keycloak, ColetorLogs logs, string email, string senha) =>
        AppTeste.IniciarAsync(infraestrutura, builder =>
        {
            keycloak.Configurar(builder);
            Configurar(builder, logs, email, senha);
        }, administradorInicial: true);

    private static void Configurar(IWebHostBuilder builder, ColetorLogs logs, string email, string senha)
    {
        builder.UseSetting("Bootstrap:EmailAdministrador", email);
        builder.UseSetting("Bootstrap:SenhaTemporaria", senha);
        builder.ConfigureLogging(logging => logging.AddProvider(logs));
    }

    private static Task Execucao(IAlbaHost host) =>
        host.Services.GetServices<IHostedService>().OfType<AdministradorInicialHostedService>().Single().ExecuteTask
            ?? throw new InvalidOperationException("O administrador inicial não começou.");

    private static Task EsperarOAdministradorInicialAsync(IAlbaHost host) =>
        Execucao(host).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
}
