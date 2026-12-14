using IntegrationHub.Application.Common.Metrics;
using IntegrationHub.Connectors.Salesforce.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WireMock;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace IntegrationHub.Connectors.Salesforce.Tests;

// Salesforce falso no WireMock: o pedido de token por client credentials e a REST API, com cada chamada guardada. As
// respostas seguem o formato gravado na org de dev, com valores inventados.
public sealed class SalesforceFalso : IDisposable
{
    public const string ClientId = "client-id-de-teste";
    public const string ClientSecret = "segredo-de-teste";
    public const string CaminhoDoToken = "/services/oauth2/token";
    public const string CaminhoDaApi = "/services/data/v68.0/";

    private const string CenarioDoToken = "token";
    private const string SegundoToken = "segundo";

    private readonly WireMockServer _servidor = WireMockServer.Start();

    public string Url => _servidor.Url ?? throw new InvalidOperationException("O Salesforce falso não subiu.");

    public WireMockServer Servidor => _servidor;

    public void ResponderAoToken(string accessToken, TimeSpan? espera = null)
    {
        var resposta = Json(200, CorpoDoToken(accessToken));
        if (espera is not null)
            resposta.WithDelay(espera.Value);

        _servidor.Given(Request.Create().WithPath(CaminhoDoToken).UsingPost()).RespondWith(resposta);
    }

    // O primeiro pedido recebe o primeiro token; os seguintes, o segundo.
    public void ResponderAoTokenEmSequencia(string primeiro, string segundo)
    {
        _servidor.Given(Request.Create().WithPath(CaminhoDoToken).UsingPost())
            .InScenario(CenarioDoToken)
            .WillSetStateTo(SegundoToken)
            .RespondWith(Json(200, CorpoDoToken(primeiro)));
        _servidor.Given(Request.Create().WithPath(CaminhoDoToken).UsingPost())
            .InScenario(CenarioDoToken)
            .WhenStateIs(SegundoToken)
            .RespondWith(Json(200, CorpoDoToken(segundo)));
    }

    public void ResponderAoTokenComStatus(int status, object corpo) =>
        _servidor.Given(Request.Create().WithPath(CaminhoDoToken).UsingPost()).RespondWith(Json(status, corpo));

    // Responde na REST API ao método ("*" para qualquer um) e caminho (relativo a /services/data/v68.0/).
    public void Responder(string metodo, string caminho, int status, object? corpo = null)
    {
        var requisicao = Request.Create().WithPath(CaminhoDaApi + caminho);
        requisicao = metodo == "*" ? requisicao.UsingAnyMethod() : requisicao.UsingMethod(metodo);

        _servidor.Given(requisicao).RespondWith(corpo is null ? Response.Create().WithStatusCode(status) : Json(status, corpo));
    }

    // Corpo de cada pedido de token, já separado em campos do formulário.
    public List<Dictionary<string, string>> ChamadasAoToken() =>
        Chamadas()
            .Where(chamada => chamada.Path == CaminhoDoToken)
            .Select(chamada => CamposDoFormulario(chamada.Body ?? string.Empty))
            .ToList();

    public List<IRequestMessage> ChamadasApi() =>
        Chamadas().Where(chamada => chamada.Path.StartsWith(CaminhoDaApi, StringComparison.Ordinal)).ToList();

    // O SOQL de cada GET query, já decodificado.
    public List<string> Consultas() =>
        ChamadasApi()
            .Where(chamada => chamada.Method == "GET" && chamada.Path == CaminhoDaApi + "query")
            .Select(chamada => Uri.UnescapeDataString((chamada.RawQuery ?? string.Empty).Replace("?q=", string.Empty)))
            .ToList();

    public static string Cabecalho(IRequestMessage chamada, string nome) =>
        (chamada.Headers ?? new Dictionary<string, WireMock.Types.WireMockList<string>>())
            .Where(cabecalho => string.Equals(cabecalho.Key, nome, StringComparison.OrdinalIgnoreCase))
            .SelectMany(cabecalho => cabecalho.Value)
            .Single();

    // Host do Development com o conector apontado para este Salesforce falso (ou para outro endereço). As métricas do hub
    // entram como na Api, onde vêm do AddApplication.
    public IHost CriarHost(ColetorLogs? logs = null, string? urlDoDominio = null, Action<IServiceCollection>? configurar = null)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{SalesforceOptions.Secao}:UrlDoDominio"] = urlDoDominio ?? Url,
            [$"{SalesforceOptions.Secao}:ClientId"] = ClientId,
            [$"{SalesforceOptions.Secao}:ClientSecret"] = ClientSecret
        });
        if (logs is not null)
            builder.Logging.AddProvider(logs);
        builder.Services.AddMetrics();
        builder.Services.AddSingleton<IIntegrationHubMetrics, IntegrationHubMetrics>();
        builder.Services.AddSalesforceConnector(builder.Configuration);
        configurar?.Invoke(builder.Services);

        return builder.Build();
    }

    public void Dispose() => _servidor.Dispose();

    public static IResponseBuilder Json(int status, object corpo) =>
        Response.Create().WithStatusCode(status).WithHeader("Content-Type", "application/json").WithBodyAsJson(corpo);

    // Os campos que a org devolve no client credentials; sem expires_in.
    private object CorpoDoToken(string accessToken) => new
    {
        access_token = accessToken,
        id = $"{Url}/id/00D000000000000AAA/005000000000000AAA",
        instance_url = Url,
        issued_at = "1765558893000",
        scope = "api",
        signature = "YXNzaW5hdHVyYS1kZS10ZXN0ZQ==",
        token_type = "Bearer"
    };

    private List<IRequestMessage> Chamadas() =>
        _servidor.LogEntries.Select(entrada => entrada.RequestMessage).OfType<IRequestMessage>().ToList();

    private static Dictionary<string, string> CamposDoFormulario(string corpo) =>
        corpo.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(campo => campo.Split('=', 2))
            .ToDictionary(partes => Decodificar(partes[0]), partes => partes.Length > 1 ? Decodificar(partes[1]) : string.Empty);

    private static string Decodificar(string valor) => Uri.UnescapeDataString(valor.Replace('+', ' '));
}
