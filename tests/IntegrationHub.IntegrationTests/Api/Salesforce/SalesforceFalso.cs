using Microsoft.AspNetCore.Hosting;
using WireMock;
using WireMock.Matchers;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;
using WireMock.Types;

namespace IntegrationHub.IntegrationTests.Api.Salesforce;

// Salesforce falso do conector: o pedido de token por client credentials e a REST API, com cada chamada guardada. Um por
// teste, para contar só as chamadas daquele teste. As respostas seguem o formato gravado na org de dev.
public sealed class SalesforceFalso : IDisposable
{
    public const string CaminhoDoToken = "/services/oauth2/token";
    public const string CaminhoDaApi = "/services/data/v68.0/";

    private const string UsoDaApi = "api-usage=18/15000";

    private readonly WireMockServer _servidor = WireMockServer.Start();

    // O token sai como na org: sem expires_in. Prioridade baixa: o ResponderAoToken do teste vale por cima dele.
    public SalesforceFalso() =>
        _servidor.Given(Request.Create().WithPath(CaminhoDoToken).UsingPost())
            .AtPriority(10)
            .RespondWith(Json(200, new
            {
                access_token = "token-do-conector",
                id = $"{Url}/id/00D000000000000AAA/005000000000000AAA",
                instance_url = Url,
                issued_at = "1765558893000",
                scope = "api",
                signature = "YXNzaW5hdHVyYS1kZS10ZXN0ZQ==",
                token_type = "Bearer"
            }));

    public string Url => _servidor.Url ?? throw new InvalidOperationException("O Salesforce falso não subiu.");

    // Aponta o conector do host de teste para este Salesforce falso (o ClientId e o ClientSecret vêm do AppTeste).
    public void Configurar(IWebHostBuilder builder) => builder.UseSetting("Conectores:Salesforce:UrlDoDominio", Url);

    // Responde na REST API ao método e ao caminho (relativo a /services/data/v68.0/), com o uso da API no cabeçalho; com
    // espera, a resposta demora esse tempo.
    public void Responder(string metodo, string caminho, int status, object? corpo = null, TimeSpan? espera = null)
    {
        var resposta = corpo is null ? Response.Create().WithStatusCode(status) : Json(status, corpo);
        if (espera is not null)
            resposta.WithDelay(espera.Value);

        _servidor.Given(Request.Create().WithPath(CaminhoDaApi + caminho).UsingMethod(metodo))
            .RespondWith(resposta.WithHeader("Sforce-Limit-Info", UsoDaApi));
    }

    // Avisa quando a chamada chega e só responde depois da espera, para quem chamou desistir com ela já enviada.
    public void ResponderDepoisDeAvisar(string metodo, string caminho, int status, TimeSpan espera, Action aoChegar) =>
        _servidor.Given(Request.Create().WithPath(CaminhoDaApi + caminho).UsingMethod(metodo))
            .RespondWith(Response.Create().WithCallback(async _ =>
            {
                aoChegar();
                await Task.Delay(espera);
                return new ResponseMessage
                {
                    StatusCode = status,
                    Headers = new Dictionary<string, WireMockList<string>> { ["Sforce-Limit-Info"] = new(UsoDaApi) }
                };
            }));

    // Responde ao GET query cujo SOQL, já decodificado, contém o trecho (expressão regular); com dois que casam, vale o de
    // prioridade menor.
    public void ResponderConsulta(string trechoDoSoql, int status, object corpo, int prioridade = 5) =>
        _servidor.Given(Request.Create().WithPath(CaminhoDaApi + "query").UsingGet().WithParam("q", new RegexMatcher(trechoDoSoql)))
            .AtPriority(prioridade)
            .RespondWith(Json(status, corpo).WithHeader("Sforce-Limit-Info", UsoDaApi));

    // Troca a resposta do pedido de token, por exemplo pela recusa da credencial.
    public void ResponderAoToken(int status, object corpo) =>
        _servidor.Given(Request.Create().WithPath(CaminhoDoToken).UsingPost()).AtPriority(1).RespondWith(Json(status, corpo));

    public List<IRequestMessage> Chamadas() =>
        _servidor.LogEntries.Select(entrada => entrada.RequestMessage).OfType<IRequestMessage>().ToList();

    public List<IRequestMessage> ChamadasApi() =>
        Chamadas().Where(chamada => chamada.Path.StartsWith(CaminhoDaApi, StringComparison.Ordinal)).ToList();

    // O SOQL de cada GET query, já decodificado.
    public List<string> Consultas() =>
        ChamadasApi()
            .Where(chamada => chamada.Method == "GET" && chamada.Path == CaminhoDaApi + "query")
            .Select(chamada => Uri.UnescapeDataString((chamada.RawQuery ?? string.Empty).Replace("?q=", string.Empty)))
            .ToList();

    public void Dispose() => _servidor.Dispose();

    private static IResponseBuilder Json(int status, object corpo) =>
        Response.Create().WithStatusCode(status).WithHeader("Content-Type", "application/json").WithBodyAsJson(corpo);
}
