using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Connectors.Salesforce.Authentication;
using IntegrationHub.Connectors.Salesforce.Http;
using IntegrationHub.Connectors.Salesforce.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

namespace IntegrationHub.Connectors.Salesforce.Tests.Http;

public sealed class SalesforceIndisponivelHandlerTests
{
    private const string Codigo = "comum.salesforce_indisponivel";
    private const string Mensagem = "Não foi possível falar com o Salesforce. Tente de novo em alguns minutos.";
    private const string ConsultaComDadoPessoal = "query?q=SELECT+Id+FROM+Contact+WHERE+Email+%3D+%27ana.teste%40exemplo.com%27";

    [Fact]
    public async Task DeveTraduzirEmIndisponivelComWarning_QuandoOSalesforceFalharOuDemorar()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        ResponderAoPatch(salesforce, "003gL00000ERRO500A", Erro(500, "corpo-do-erro-500"));
        ResponderAoPatch(salesforce, "003gL00000ERRO502A", Erro(502, "corpo-do-erro-502"));
        salesforce.Servidor.Given(Request.Create().WithPath(SalesforceFalso.CaminhoDaApi + "query").UsingGet())
            .RespondWith(Erro(503, "corpo-do-erro-503"));
        ResponderAoPatch(salesforce, "003gL00000DEMORADO", Response.Create().WithStatusCode(204).WithDelay(TimeSpan.FromSeconds(12)));
        using var tokenComErro500 = new SalesforceFalso();
        tokenComErro500.ResponderAoTokenComStatus(500, new { error = "corpo-do-erro-token" });
        using var tokenComErro503 = new SalesforceFalso();
        tokenComErro503.ResponderAoTokenComStatus(503, new { error = "corpo-do-erro-token" });
        var logs = new ColetorLogs();
        using var host = salesforce.CriarHost(logs);
        using var hostDoToken500 = tokenComErro500.CriarHost(logs);
        using var hostDoToken503 = tokenComErro503.CriarHost(logs);

        var erro500 = await FalhaAsync(Cliente(host, salesforce.Url), Patch("003gL00000ERRO500A"));
        var erro502 = await FalhaAsync(Cliente(host, salesforce.Url), Patch("003gL00000ERRO502A"));
        var erro503 = await FalhaAsync(Cliente(host, salesforce.Url), new HttpRequestMessage(HttpMethod.Get, ConsultaComDadoPessoal));
        var token500 = await FalhaAsync(Cliente(hostDoToken500, tokenComErro500.Url), Patch("003gL00001MkfZHQAZ"));
        var token503 = await FalhaAsync(Cliente(hostDoToken503, tokenComErro503.Url), Patch("003gL00001MkfZHQAZ"));
        var portaFechada = await FalhaAsync(Cliente(host, $"http://127.0.0.1:{PortaFechada()}"), Patch("003gL00001MkfZHQAZ"));
        var demora = await FalhaAsync(Cliente(host, salesforce.Url), Patch("003gL00000DEMORADO"));

        foreach (var falha in new[] { erro500, erro502, erro503, token500, token503, portaFechada, demora })
        {
            falha.Codigo.ShouldBe(Codigo);
            falha.Message.ShouldBe(Mensagem);
        }
        var avisos = logs.Da<SalesforceIndisponivelHandler>();
        avisos.ShouldAllBe(aviso => aviso.Nivel == LogLevel.Warning);
        avisos.Select(aviso => aviso.Texto.Split(" | ")[0]).ShouldBe(
        [
            "O Salesforce respondeu 500 ao PATCH.",
            "O Salesforce respondeu 502 ao PATCH.",
            "O Salesforce respondeu 503 ao GET.",
            "O Salesforce não respondeu ao PATCH (HttpRequestException).",
            "O Salesforce não respondeu ao PATCH (HttpRequestException).",
            "O Salesforce não respondeu ao PATCH (HttpRequestException).",
            "O Salesforce não respondeu ao PATCH (TimeoutRejectedException)."
        ]);
        avisos.ShouldAllBe(aviso => !aviso.Texto.Contains("sobjects") && !aviso.Texto.Contains("003gL") && !aviso.Texto.Contains("query"));
        logs.Registros.ShouldAllBe(registro =>
            !registro.Texto.Contains("corpo-do-erro") && !registro.Texto.Contains("ana.teste") && !registro.Texto.Contains("SELECT"));
    }

    [Fact]
    public async Task DeveTraduzirEmIndisponivelEAvisarDoLimite_QuandoACotaDoSalesforceAcabar()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Servidor.Given(Request.Create().WithPath(SalesforceFalso.CaminhoDaApi + "query").UsingGet())
            .RespondWith(SalesforceFalso.Json(403, new[] { new { message = "TotalRequests Limit exceeded.", errorCode = "REQUEST_LIMIT_EXCEEDED" } }));
        var logs = new ColetorLogs();
        using var host = salesforce.CriarHost(logs);

        var falha = await FalhaAsync(Cliente(host, salesforce.Url), new HttpRequestMessage(HttpMethod.Get, ConsultaComDadoPessoal));

        falha.Codigo.ShouldBe(Codigo);
        falha.Message.ShouldBe(Mensagem);
        logs.Da<SalesforceIndisponivelHandler>().ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            aviso => aviso.Nivel.ShouldBe(LogLevel.Warning),
            aviso => aviso.Texto.ShouldStartWith("O Salesforce recusou por limite de uso da API (REQUEST_LIMIT_EXCEEDED)."));
        logs.Registros.ShouldAllBe(registro => !registro.Texto.Contains("TotalRequests Limit exceeded") && !registro.Texto.Contains("ana.teste"));
        salesforce.ChamadasApi().Count.ShouldBe(1);
    }

    [Fact]
    public async Task DeveTraduzirEmIndisponivel_QuandoOSalesforceResponder429()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        ResponderAoPatch(salesforce, "003gL00001MkfZHQAZ", Erro(429, "corpo-do-erro-429"));
        var logs = new ColetorLogs();
        using var host = salesforce.CriarHost(logs);

        var falha = await FalhaAsync(Cliente(host, salesforce.Url), Patch("003gL00001MkfZHQAZ"));

        falha.Codigo.ShouldBe(Codigo);
        falha.Message.ShouldBe(Mensagem);
        logs.Da<SalesforceIndisponivelHandler>().ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            aviso => aviso.Nivel.ShouldBe(LogLevel.Warning),
            aviso => aviso.Texto.ShouldStartWith("O Salesforce respondeu 429 ao PATCH."));
        logs.Registros.ShouldAllBe(registro => !registro.Texto.Contains("corpo-do-erro") && !registro.Texto.Contains("ana.teste"));
    }

    [Fact]
    public async Task DeveDevolverO403Intacto_QuandoOSalesforceNegarPorOutroMotivo()
    {
        const string corpo = """[{"message":"insufficient access rights on object id","errorCode":"INSUFFICIENT_ACCESS"}]""";
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        ResponderAoPatch(salesforce, "003gL00001MkfZHQAZ",
            Response.Create().WithStatusCode(403).WithHeader("Content-Type", "application/json;charset=UTF-8").WithBody(corpo));
        var logs = new ColetorLogs();
        using var host = salesforce.CriarHost(logs);
        using var cliente = Cliente(host, salesforce.Url);

        using var resposta = await cliente.SendAsync(Patch("003gL00001MkfZHQAZ"), TestContext.Current.CancellationToken);

        resposta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe(corpo);
        logs.Da<SalesforceIndisponivelHandler>().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveManterOCancelamento_QuandoQuemChamouDesistir()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Servidor.Given(Request.Create().WithPath(SalesforceFalso.CaminhoDaApi + "query").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithDelay(TimeSpan.FromSeconds(3)));
        using var host = salesforce.CriarHost();
        using var cliente = Cliente(host, salesforce.Url);
        using var desistencia = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        desistencia.CancelAfter(TimeSpan.FromMilliseconds(300));

        var falha = await Should.ThrowAsync<Exception>(() => cliente.GetAsync(ConsultaComDadoPessoal, desistencia.Token));

        falha.ShouldBeAssignableTo<OperationCanceledException>();
    }

    private static void ResponderAoPatch(SalesforceFalso salesforce, string idCrm, IResponseBuilder resposta) =>
        salesforce.Servidor.Given(Request.Create().WithPath($"{SalesforceFalso.CaminhoDaApi}sobjects/Contact/{idCrm}").UsingPatch())
            .RespondWith(resposta);

    private static IResponseBuilder Erro(int status, string mensagem) =>
        SalesforceFalso.Json(status, new[] { new { message = mensagem, errorCode = "UNKNOWN_EXCEPTION" } });

    private static HttpRequestMessage Patch(string idCrm) =>
        new(HttpMethod.Patch, $"sobjects/Contact/{idCrm}") { Content = JsonContent.Create(new { Email = "ana.teste@exemplo.com" }) };

    private static async Task<ServiceUnavailableException> FalhaAsync(HttpClient cliente, HttpRequestMessage requisicao)
    {
        using (cliente)
        using (requisicao)
            return await Should.ThrowAsync<ServiceUnavailableException>(() => cliente.SendAsync(requisicao, TestContext.Current.CancellationToken));
    }

    // A ordem do conector: indisponibilidade por fora, autenticação e, por dentro, a resiliência. A resiliência vem do
    // pipeline do cliente do token, montado com a mesma configuração do conector (10 s por tentativa, 30 s no total).
    private static HttpClient Cliente(IHost host, string urlDaApi)
    {
        var indisponivel = ActivatorUtilities.CreateInstance<SalesforceIndisponivelHandler>(host.Services);
        var autenticacao = ActivatorUtilities.CreateInstance<SalesforceAutenticacaoHandler>(host.Services);
        autenticacao.InnerHandler = host.Services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(SalesforceOptions.ClienteDeToken);
        indisponivel.InnerHandler = autenticacao;

        return new HttpClient(indisponivel) { BaseAddress = new Uri(urlDaApi.TrimEnd('/') + SalesforceFalso.CaminhoDaApi) };
    }

    private static int PortaFechada()
    {
        using var ouvinte = new TcpListener(IPAddress.Loopback, 0);
        ouvinte.Start();
        var porta = ((IPEndPoint)ouvinte.LocalEndpoint).Port;
        ouvinte.Stop();

        return porta;
    }
}
