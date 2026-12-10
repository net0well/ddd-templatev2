using IntegrationHub.Web.Tests;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

[assembly: AssemblyFixture(typeof(Infraestrutura))]

namespace IntegrationHub.Web.Tests;

// Sobe uma vez para todos os testes um coletor OTLP falso, para o Web não esperar um coletor que não existe a cada
// host que para, e um Keycloak falso só com o discovery (o teste que precisa do endpoint de token sobe o seu).
public sealed class Infraestrutura : IDisposable
{
    private readonly WireMockServer _coletorDeTelemetria = WireMockServer.Start();

    public Infraestrutura() =>
        _coletorDeTelemetria
            .Given(Request.Create().WithPath("/v1/*").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200));

    public KeycloakFalso Keycloak { get; } = new();

    public string EnderecoDoColetorDeTelemetria =>
        _coletorDeTelemetria.Url ?? throw new InvalidOperationException("O coletor de telemetria não subiu.");

    public void Dispose()
    {
        _coletorDeTelemetria.Dispose();
        Keycloak.Dispose();
    }
}
