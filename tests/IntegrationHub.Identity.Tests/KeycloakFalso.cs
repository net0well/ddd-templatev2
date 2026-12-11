using IntegrationHub.Identity.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WireMock;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace IntegrationHub.Identity.Tests;

// Keycloak falso no WireMock: o endpoint de token do realm integrationhub e a Admin API, com cada chamada guardada.
public sealed class KeycloakFalso : IDisposable
{
    public const string ClientSecret = "segredo-de-teste";
    public const string CaminhoDoToken = "/realms/integrationhub/protocol/openid-connect/token";
    public const string CaminhoAdmin = "/admin/realms/integrationhub/";

    private const string CenarioDoToken = "token";
    private const string SegundoToken = "segundo";

    private readonly WireMockServer _servidor = WireMockServer.Start();

    public string Url => _servidor.Url ?? throw new InvalidOperationException("O Keycloak falso não subiu.");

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

    // Responde na Admin API ao método ("*" para qualquer um) e caminho (relativo a /admin/realms/integrationhub/), com os
    // parâmetros de query pedidos.
    public void ResponderAdmin(string metodo, string caminho, int status, object? corpo = null, params (string Nome, string Valor)[] parametros)
    {
        var requisicao = Request.Create().WithPath(CaminhoAdmin + caminho);
        requisicao = metodo == "*" ? requisicao.UsingAnyMethod() : requisicao.UsingMethod(metodo);
        foreach (var (nome, valor) in parametros)
            requisicao = requisicao.WithParam(nome, valor);

        _servidor.Given(requisicao).RespondWith(corpo is null ? Response.Create().WithStatusCode(status) : Json(status, corpo));
    }

    public void ResponderAoTokenComStatus(int status, object corpo) =>
        _servidor.Given(Request.Create().WithPath(CaminhoDoToken).UsingPost()).RespondWith(Json(status, corpo));

    // Corpo de cada pedido de token, já separado em campos do formulário.
    public List<Dictionary<string, string>> ChamadasAoToken() =>
        Chamadas()
            .Where(chamada => chamada.Path == CaminhoDoToken)
            .Select(chamada => CamposDoFormulario(chamada.Body ?? string.Empty))
            .ToList();

    public List<IRequestMessage> ChamadasAdmin() =>
        Chamadas().Where(chamada => chamada.Path.StartsWith(CaminhoAdmin, StringComparison.Ordinal)).ToList();

    public static string Cabecalho(IRequestMessage chamada, string nome) =>
        (chamada.Headers ?? new Dictionary<string, WireMock.Types.WireMockList<string>>())
            .Where(cabecalho => string.Equals(cabecalho.Key, nome, StringComparison.OrdinalIgnoreCase))
            .SelectMany(cabecalho => cabecalho.Value)
            .Single();

    // Host do Development com a gestão de usuários apontada para este Keycloak falso (ou para outro endereço).
    public IHost CriarHost(ColetorLogs? logs = null, string? urlBase = null, int maximoUsuarios = 1000)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{KeycloakOptions.Secao}:UrlBase"] = urlBase ?? Url,
            [$"{KeycloakOptions.Secao}:ClientSecret"] = ClientSecret,
            [$"{KeycloakOptions.Secao}:MaximoUsuarios"] = $"{maximoUsuarios}"
        });
        if (logs is not null)
            builder.Logging.AddProvider(logs);
        builder.Services.AddKeycloakIdentity(builder.Configuration);

        return builder.Build();
    }

    public void Dispose() => _servidor.Dispose();

    public static IResponseBuilder Json(int status, object corpo) =>
        Response.Create().WithStatusCode(status).WithHeader("Content-Type", "application/json").WithBodyAsJson(corpo);

    private static object CorpoDoToken(string accessToken) =>
        new { access_token = accessToken, token_type = "Bearer", expires_in = 300 };

    private List<IRequestMessage> Chamadas() =>
        _servidor.LogEntries.Select(entrada => entrada.RequestMessage).OfType<IRequestMessage>().ToList();

    private static Dictionary<string, string> CamposDoFormulario(string corpo) =>
        corpo.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(campo => campo.Split('=', 2))
            .ToDictionary(partes => Decodificar(partes[0]), partes => partes.Length > 1 ? Decodificar(partes[1]) : string.Empty);

    private static string Decodificar(string valor) => Uri.UnescapeDataString(valor.Replace('+', ' '));
}
