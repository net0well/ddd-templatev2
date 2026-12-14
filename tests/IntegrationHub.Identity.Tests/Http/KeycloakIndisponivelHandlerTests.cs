using System.Net;
using System.Net.Sockets;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Identity.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

namespace IntegrationHub.Identity.Tests.Http;

public sealed class KeycloakIndisponivelHandlerTests
{
    private const string CaminhoComDadoPessoal = "users?email=ana.teste%40exemplo.com&exact=true";

    [Fact]
    public async Task DeveTraduzirEmIndisponivel_QuandoOKeycloakFalharOuDemorar()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("token-de-teste");
        keycloak.Servidor.Given(Request.Create().WithPath(KeycloakFalso.CaminhoAdmin + "users").UsingPut())
            .RespondWith(Response.Create().WithStatusCode(500));
        keycloak.Servidor.Given(Request.Create().WithPath(KeycloakFalso.CaminhoAdmin + "users").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(201).WithDelay(TimeSpan.FromSeconds(7)));
        using var tokenComErro = new KeycloakFalso();
        tokenComErro.ResponderAoTokenComStatus(503, new { error = "erro_de_teste" });
        var logs = new ColetorLogs();
        using var host = keycloak.CriarHost(logs);
        using var hostDoTokenComErro = tokenComErro.CriarHost();
        using var hostSemKeycloak = keycloak.CriarHost(urlBase: $"http://127.0.0.1:{PortaFechada()}");

        var erroDeServidor = await FalhaAsync(host, HttpMethod.Put, CaminhoComDadoPessoal);
        var erroNoToken = await FalhaAsync(hostDoTokenComErro, HttpMethod.Get, "users");
        var portaFechada = await FalhaAsync(hostSemKeycloak, HttpMethod.Get, "users");
        var demora = await FalhaAsync(host, HttpMethod.Post, "users");

        foreach (var falha in new[] { erroDeServidor, erroNoToken, portaFechada, demora })
        {
            falha.Codigo.ShouldBe("usuarios.keycloak_indisponivel");
            falha.Message.ShouldBe("Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.");
        }
        var avisos = logs.Da<KeycloakIndisponivelHandler>();
        avisos.Count.ShouldBe(2);
        avisos.ShouldAllBe(aviso => aviso.Nivel == LogLevel.Warning);
        avisos[0].Texto.ShouldStartWith("O Keycloak respondeu 500 ao PUT.");
        avisos[1].Texto.ShouldStartWith("O Keycloak não respondeu ao POST.");
        avisos.ShouldAllBe(aviso => !aviso.Texto.Contains("ana.teste") && !aviso.Texto.Contains("users"));
    }

    [Fact]
    public async Task DeveManterOCancelamento_QuandoQuemChamouDesistir()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("token-de-teste");
        keycloak.Servidor.Given(Request.Create().WithPath(KeycloakFalso.CaminhoAdmin + "users").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithDelay(TimeSpan.FromSeconds(3)));
        using var host = keycloak.CriarHost();
        var cliente = host.Services.GetRequiredService<KeycloakAdminClient>();
        using var desistencia = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        desistencia.CancelAfter(TimeSpan.FromMilliseconds(300));

        var falha = await Should.ThrowAsync<Exception>(() => cliente.EnviarAsync(HttpMethod.Get, "users", null, desistencia.Token));

        falha.ShouldBeAssignableTo<OperationCanceledException>();
    }

    private static Task<ServiceUnavailableException> FalhaAsync(IHost host, HttpMethod metodo, string caminho) =>
        Should.ThrowAsync<ServiceUnavailableException>(() =>
            host.Services.GetRequiredService<KeycloakAdminClient>().EnviarAsync(metodo, caminho, null, TestContext.Current.CancellationToken));

    private static int PortaFechada()
    {
        using var ouvinte = new TcpListener(IPAddress.Loopback, 0);
        ouvinte.Start();
        var porta = ((IPEndPoint)ouvinte.LocalEndpoint).Port;
        ouvinte.Stop();

        return porta;
    }
}
