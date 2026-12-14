using System.Net;
using System.Net.Http.Json;
using IntegrationHub.Connectors.Salesforce.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

namespace IntegrationHub.Connectors.Salesforce.Tests.Authentication;

public sealed class SalesforceAutenticacaoHandlerTests
{
    private const string Consulta = "query?q=SELECT+Id+FROM+Lead+LIMIT+1";

    // Corpo do 401 gravado na org de dev, sem o cabeçalho Sforce-Limit-Info.
    private static readonly object[] SessaoInvalida = [new { message = "Session expired or invalid", errorCode = "INVALID_SESSION_ID" }];

    [Fact]
    public async Task DeveDescartarPedirOutroERepetirUmaVez_QuandoOSalesforceResponder401()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoTokenEmSequencia("token-vencido", "token-novo");
        ResponderAConsulta(salesforce, "Bearer token-vencido", SalesforceFalso.Json(401, SessaoInvalida));
        ResponderAConsulta(salesforce, "Bearer token-novo", SalesforceFalso.Json(200, UmLead()));
        using var host = salesforce.CriarHost();
        using var cliente = ClienteComAutenticacao(host, salesforce);

        using var resposta = await cliente.GetAsync(Consulta, TestContext.Current.CancellationToken);
        var pedidosDeToken = salesforce.ChamadasAoToken().Count;
        var tokenGuardado = await host.Services.GetRequiredService<ISalesforceTokenProvider>().ObterAsync(TestContext.Current.CancellationToken);

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        salesforce.ChamadasApi().Select(chamada => SalesforceFalso.Cabecalho(chamada, "Authorization"))
            .ShouldBe(["Bearer token-vencido", "Bearer token-novo"]);
        pedidosDeToken.ShouldBe(2);
        // O token novo fica no cache no lugar do recusado.
        tokenGuardado.ShouldBe("token-novo");
        salesforce.ChamadasAoToken().Count.ShouldBe(2);
    }

    [Fact]
    public async Task DeveRegistrarWarningSemOToken_QuandoRenovarDepoisDo401()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoTokenEmSequencia("token-vencido", "token-novo");
        ResponderAConsulta(salesforce, "Bearer token-vencido", SalesforceFalso.Json(401, SessaoInvalida));
        ResponderAConsulta(salesforce, "Bearer token-novo", SalesforceFalso.Json(200, UmLead()));
        var logs = new ColetorLogs();
        using var host = salesforce.CriarHost(logs);
        using var cliente = ClienteComAutenticacao(host, salesforce);

        using var resposta = await cliente.GetAsync(Consulta, TestContext.Current.CancellationToken);

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        logs.Da<SalesforceAutenticacaoHandler>().ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            registro => registro.Nivel.ShouldBe(LogLevel.Warning),
            registro => registro.Texto.ShouldStartWith("O Salesforce recusou o token (401); o conector pede outro e repete a chamada."));
        logs.Registros.ShouldAllBe(registro => !registro.Texto.Contains("token-vencido") && !registro.Texto.Contains("token-novo"));
    }

    // O token guardado funcionou numa chamada e, com a sessão ociosa, passou a ser recusado.
    [Fact]
    public async Task DeveAtenderNormalmente_QuandoASessaoExpirarPorInatividade()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoTokenEmSequencia("token-ocioso", "token-novo");
        salesforce.Servidor.Given(RequisicaoDeConsulta("Bearer token-ocioso"))
            .InScenario("sessao")
            .WillSetStateTo("ociosa")
            .RespondWith(SalesforceFalso.Json(200, UmLead()));
        salesforce.Servidor.Given(RequisicaoDeConsulta("Bearer token-ocioso"))
            .InScenario("sessao")
            .WhenStateIs("ociosa")
            .RespondWith(SalesforceFalso.Json(401, SessaoInvalida));
        ResponderAConsulta(salesforce, "Bearer token-novo", SalesforceFalso.Json(200, UmLead()));
        using var host = salesforce.CriarHost();
        using var cliente = ClienteComAutenticacao(host, salesforce);

        using var antes = await cliente.GetAsync(Consulta, TestContext.Current.CancellationToken);
        using var depois = await cliente.GetAsync(Consulta, TestContext.Current.CancellationToken);

        antes.StatusCode.ShouldBe(HttpStatusCode.OK);
        depois.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await depois.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("00QgL00000m8lSjUAI");
        salesforce.ChamadasApi().Select(chamada => SalesforceFalso.Cabecalho(chamada, "Authorization"))
            .ShouldBe(["Bearer token-ocioso", "Bearer token-ocioso", "Bearer token-novo"]);
        salesforce.ChamadasAoToken().Count.ShouldBe(2);
    }

    [Fact]
    public async Task DeveDevolverO401SemTerceiraChamada_QuandoOTokenNovoTambemForRecusado()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoTokenEmSequencia("token-vencido", "token-novo");
        ResponderAConsulta(salesforce, "Bearer *", SalesforceFalso.Json(401, SessaoInvalida));
        using var host = salesforce.CriarHost();
        using var cliente = ClienteComAutenticacao(host, salesforce);

        using var resposta = await cliente.GetAsync(Consulta, TestContext.Current.CancellationToken);

        resposta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        salesforce.ChamadasApi().Select(chamada => SalesforceFalso.Cabecalho(chamada, "Authorization"))
            .ShouldBe(["Bearer token-vencido", "Bearer token-novo"]);
        salesforce.ChamadasAoToken().Count.ShouldBe(2);
    }

    [Fact]
    public async Task DeveRepetirOPatchComOMesmoCorpo_QuandoOSalesforceResponder401()
    {
        const string caminho = "sobjects/Contact/003gL00001MkfZHQAZ";
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoTokenEmSequencia("token-vencido", "token-novo");
        salesforce.Servidor.Given(Request.Create().WithPath(SalesforceFalso.CaminhoDaApi + caminho).UsingPatch().WithHeader("Authorization", "Bearer token-vencido"))
            .RespondWith(SalesforceFalso.Json(401, SessaoInvalida));
        salesforce.Servidor.Given(Request.Create().WithPath(SalesforceFalso.CaminhoDaApi + caminho).UsingPatch().WithHeader("Authorization", "Bearer token-novo"))
            .RespondWith(Response.Create().WithStatusCode(204));
        using var host = salesforce.CriarHost();
        using var cliente = ClienteComAutenticacao(host, salesforce);
        using var requisicao = new HttpRequestMessage(HttpMethod.Patch, caminho)
        {
            Content = JsonContent.Create(new Dictionary<string, string> { ["Title"] = "Comprador" })
        };

        using var resposta = await cliente.SendAsync(requisicao, TestContext.Current.CancellationToken);

        resposta.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var chamadas = salesforce.ChamadasApi();
        chamadas.Select(chamada => SalesforceFalso.Cabecalho(chamada, "Authorization")).ShouldBe(["Bearer token-vencido", "Bearer token-novo"]);
        chamadas.ShouldAllBe(chamada => chamada.Method == "PATCH" && chamada.Path == SalesforceFalso.CaminhoDaApi + caminho);
        chamadas.Select(chamada => chamada.Body).ShouldBe(["""{"Title":"Comprador"}""", """{"Title":"Comprador"}"""]);
        chamadas.Select(chamada => SalesforceFalso.Cabecalho(chamada, "Content-Type"))
            .ShouldAllBe(tipo => tipo.StartsWith("application/json", StringComparison.Ordinal));
    }

    private static IRequestBuilder RequisicaoDeConsulta(string autorizacao) =>
        Request.Create().WithPath(SalesforceFalso.CaminhoDaApi + "query").UsingGet().WithHeader("Authorization", autorizacao);

    private static void ResponderAConsulta(SalesforceFalso salesforce, string autorizacao, IResponseBuilder resposta) =>
        salesforce.Servidor.Given(RequisicaoDeConsulta(autorizacao)).RespondWith(resposta);

    // Um lead no formato gravado da org de dev, com valores inventados.
    private static object UmLead() => new
    {
        totalSize = 1,
        done = true,
        records = new[]
        {
            new
            {
                attributes = new { type = "Lead", url = "/services/data/v68.0/sobjects/Lead/00QgL00000m8lSjUAI" },
                Id = "00QgL00000m8lSjUAI",
                Name = "Lara Teste"
            }
        }
    };

    // O handler criado como o IHttpClientFactory cria, com as dependências do host, direto na frente da rede.
    private static HttpClient ClienteComAutenticacao(IHost host, SalesforceFalso salesforce)
    {
        var autenticacao = ActivatorUtilities.CreateInstance<SalesforceAutenticacaoHandler>(host.Services);
        autenticacao.InnerHandler = new HttpClientHandler();

        return new HttpClient(autenticacao) { BaseAddress = new Uri(salesforce.Url + SalesforceFalso.CaminhoDaApi) };
    }
}
