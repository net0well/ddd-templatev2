using IntegrationHub.Bff.Tests;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

[assembly: AssemblyFixture(typeof(Infraestrutura))]

namespace IntegrationHub.Bff.Tests;

// Sobe uma vez para todos os testes um coletor OTLP falso, para o BFF não esperar um coletor que não existe a cada
// host que para, e um Keycloak falso só com o discovery (o teste que precisa do endpoint de token sobe o seu). Cria
// também o build do app que o BFF serve nos testes, como o do Angular: o index.html, arquivos com hash no nome (o do
// main em maiúsculas e os dos chunks com letras misturadas, alguns em base64url, com "_" ou "-") e arquivos sem hash.
public sealed class Infraestrutura : IDisposable
{
    public const string IndexDoApp = "<!doctype html><html lang=\"pt-BR\"><body><ih-root></ih-root></body></html>";
    public const string ArquivoComHash = "main-AJCACF4A.js";
    public const string ChunkComHash = "chunk-CaprhUjt.js";
    public const string ChunkComSublinhadoNoHash = "chunk-Ca_rhUjt.js";
    public const string ChunkComHifenNoHash = "chunk-Ca-rhUjt.js";
    public const string ConteudoComHash = "console.log('app de teste');";
    public const string ArquivoSemHash = "favicon.ico";
    public const string FonteSemHash = "x-outlined.woff2";

    private readonly WireMockServer _coletorDeTelemetria = WireMockServer.Start();

    public Infraestrutura()
    {
        _coletorDeTelemetria
            .Given(Request.Create().WithPath("/v1/*").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200));

        Directory.CreateDirectory(PastaBuild);
        File.WriteAllText(Path.Combine(PastaBuild, "index.html"), IndexDoApp);
        File.WriteAllText(Path.Combine(PastaBuild, ArquivoComHash), ConteudoComHash);
        File.WriteAllText(Path.Combine(PastaBuild, ChunkComHash), ConteudoComHash);
        File.WriteAllText(Path.Combine(PastaBuild, ChunkComSublinhadoNoHash), ConteudoComHash);
        File.WriteAllText(Path.Combine(PastaBuild, ChunkComHifenNoHash), ConteudoComHash);
        File.WriteAllBytes(Path.Combine(PastaBuild, ArquivoSemHash), [0, 0, 1, 0]);
        File.WriteAllBytes(Path.Combine(PastaBuild, FonteSemHash), [0, 1, 0, 0]);
    }

    public KeycloakFalso Keycloak { get; } = new();

    public string PastaBuild { get; } = Path.Combine(Path.GetTempPath(), "integrationhub-bff-tests", Path.GetRandomFileName());

    public string EnderecoDoColetorDeTelemetria =>
        _coletorDeTelemetria.Url ?? throw new InvalidOperationException("O coletor de telemetria não subiu.");

    public void Dispose()
    {
        _coletorDeTelemetria.Dispose();
        Keycloak.Dispose();
        Directory.Delete(PastaBuild, recursive: true);
    }
}
