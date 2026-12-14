using System.Net;
using IntegrationHub.Identity.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

namespace IntegrationHub.Identity.Tests.Authentication;

public sealed class KeycloakAutenticacaoHandlerTests
{
    [Fact]
    public async Task DeveRenovarOTokenERepetirUmaVez_QuandoAAdminApiResponder401()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoTokenEmSequencia("token-vencido", "token-novo");
        ResponderAosUsuarios(keycloak, "Bearer token-vencido", 401);
        ResponderAosUsuarios(keycloak, "Bearer token-novo", 200);
        using var host = keycloak.CriarHost();
        using var cliente = ClienteComAutenticacao(host, keycloak);

        using var resposta = await cliente.GetAsync("users", TestContext.Current.CancellationToken);

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        keycloak.ChamadasAoToken().Count.ShouldBe(2);
        keycloak.ChamadasAdmin().Select(chamada => KeycloakFalso.Cabecalho(chamada, "Authorization"))
            .ShouldBe(["Bearer token-vencido", "Bearer token-novo"]);
    }

    [Fact]
    public async Task DeveDevolverO401SemTerceiraChamada_QuandoOTokenNovoTambemForRecusado()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoTokenEmSequencia("token-vencido", "token-novo");
        ResponderAosUsuarios(keycloak, "Bearer *", 401);
        using var host = keycloak.CriarHost();
        using var cliente = ClienteComAutenticacao(host, keycloak);

        using var resposta = await cliente.GetAsync("users", TestContext.Current.CancellationToken);

        resposta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        keycloak.ChamadasAoToken().Count.ShouldBe(2);
        keycloak.ChamadasAdmin().Select(chamada => KeycloakFalso.Cabecalho(chamada, "Authorization"))
            .ShouldBe(["Bearer token-vencido", "Bearer token-novo"]);
    }

    private static void ResponderAosUsuarios(KeycloakFalso keycloak, string autorizacao, int status) =>
        keycloak.Servidor.Given(Request.Create().WithPath(KeycloakFalso.CaminhoAdmin + "users").UsingGet().WithHeader("Authorization", autorizacao))
            .RespondWith(Response.Create().WithStatusCode(status));

    private static HttpClient ClienteComAutenticacao(IHost host, KeycloakFalso keycloak)
    {
        var autenticacao = host.Services.GetRequiredService<KeycloakAutenticacaoHandler>();
        autenticacao.InnerHandler = new HttpClientHandler();

        return new HttpClient(autenticacao) { BaseAddress = new Uri(keycloak.Url + KeycloakFalso.CaminhoAdmin) };
    }
}
