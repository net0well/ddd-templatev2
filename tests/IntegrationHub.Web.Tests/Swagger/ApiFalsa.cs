using WireMock;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using WireMock.Settings;

namespace IntegrationHub.Web.Tests.Swagger;

// Api falsa no WireMock: responde a qualquer método e caminho com o status e o corpo do teste e guarda cada chamada
// que chegou. Em https, com o certificado autoassinado do WireMock.
public sealed class ApiFalsa : IDisposable
{
    private readonly WireMockServer _servidor;

    public ApiFalsa(int status, string corpo, string contentType = "application/json", bool https = false)
    {
        _servidor = WireMockServer.Start(new WireMockServerSettings { UseSSL = https });
        _servidor.Given(Request.Create().UsingAnyMethod())
            .RespondWith(Response.Create().WithStatusCode(status).WithHeader("Content-Type", contentType).WithBody(corpo));
    }

    public string Url => _servidor.Url ?? throw new InvalidOperationException("A Api falsa não subiu.");

    public List<IRequestMessage> Chamadas =>
        _servidor.LogEntries.Select(entrada => entrada.RequestMessage).OfType<IRequestMessage>().ToList();

    public void Dispose() => _servidor.Dispose();
}
