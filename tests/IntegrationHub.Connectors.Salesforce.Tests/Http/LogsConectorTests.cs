using IntegrationHub.Connectors.Salesforce.Authentication;
using IntegrationHub.Connectors.Salesforce.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;

namespace IntegrationHub.Connectors.Salesforce.Tests.Http;

public sealed class LogsConectorTests
{
    private const string TokenVencido = "token-vencido-que-nao-pode-ir-para-o-log";
    private const string TokenNovo = "token-novo-que-nao-pode-ir-para-o-log";
    private const string Soql = "SELECT Id, Name, Email FROM Lead WHERE Name LIKE 'Ana Teste%' ORDER BY Name, Id LIMIT 21 OFFSET 0";

    // Pedido de token, consulta com 401 e renovação, PATCH aceito e PATCH recusado, com todos os níveis de log ligados.
    [Fact]
    public async Task DeveNaoRegistrarTokenSegredoSoqlJsonNemCorpo_QuandoChamarOSalesforce()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoTokenEmSequencia(TokenVencido, TokenNovo);
        salesforce.Servidor.Given(Request.Create().WithPath(SalesforceFalso.CaminhoDaApi + "query").UsingGet().WithHeader("Authorization", $"Bearer {TokenVencido}"))
            .RespondWith(SalesforceFalso.Json(401, new[] { new { message = "Session expired or invalid", errorCode = "INVALID_SESSION_ID" } }));
        salesforce.Servidor.Given(Request.Create().WithPath(SalesforceFalso.CaminhoDaApi + "query").UsingGet().WithHeader("Authorization", $"Bearer {TokenNovo}"))
            .RespondWith(SalesforceFalso.Json(200, new
            {
                totalSize = 1,
                done = true,
                records = new[]
                {
                    new
                    {
                        attributes = new { type = "Lead", url = "/services/data/v68.0/sobjects/Lead/00QgL00000m8lSjUAI" },
                        Id = "00QgL00000m8lSjUAI",
                        Name = "Ana Teste",
                        Email = "ana.teste@exemplo.com"
                    }
                }
            }).WithHeader("Sforce-Limit-Info", "api-usage=26/15000"));
        salesforce.Servidor.Given(Request.Create().WithPath(SalesforceFalso.CaminhoDaApi + "sobjects/Contact/003gL00001MkfZHQAZ").UsingPatch())
            .RespondWith(Response.Create().WithStatusCode(204).WithHeader("Sforce-Limit-Info", "api-usage=27/15000"));
        salesforce.Responder("PATCH", "sobjects/Contact/003gL00001MkfZHQAB", 400, new[]
        {
            new { message = "Email: invalid email address: nao-e-um-email", errorCode = "INVALID_EMAIL_ADDRESS", fields = new[] { "Email" } }
        });
        var logs = new ColetorLogs();
        using var host = salesforce.CriarHost(logs, configurar: servicos => servicos.AddLogging(log => log.SetMinimumLevel(LogLevel.Trace)));
        var cliente = host.Services.GetRequiredService<SalesforceClient>();

        var leads = await cliente.ConsultarAsync<LeadTeste>(Soql, TestContext.Current.CancellationToken);
        var atualizado = await cliente.AtualizarAsync(
            "Contact", "003gL00001MkfZHQAZ", new { Email = "ana.teste@exemplo.com", Title = "Gerente de Compras" }, TestContext.Current.CancellationToken);
        var recusado = await cliente.AtualizarAsync(
            "Contact", "003gL00001MkfZHQAB", new { Email = "nao-e-um-email" }, TestContext.Current.CancellationToken);

        leads.ShouldHaveSingleItem().Name.ShouldBe("Ana Teste");
        atualizado.Encontrado.ShouldBeTrue();
        recusado.Erro.ShouldBe("INVALID_EMAIL_ADDRESS: Email: invalid email address: nao-e-um-email");
        logs.Registros.ShouldContain(registro => registro.Nivel == LogLevel.Trace);
        logs.Da<SalesforceTokenProvider>().Count.ShouldBe(2);
        logs.Da<SalesforceAutenticacaoHandler>().ShouldHaveSingleItem().Nivel.ShouldBe(LogLevel.Warning);
        foreach (var proibido in new[]
        {
            TokenVencido, TokenNovo, SalesforceFalso.ClientSecret, "SELECT", "LIKE", "Ana Teste", "ana.teste", "Gerente de Compras",
            "nao-e-um-email", "invalid email address", "Session expired", "totalSize"
        })
            logs.Registros.ShouldAllBe(registro => !registro.Texto.Contains(proibido), $"O log trouxe \"{proibido}\".");
    }

    private sealed record LeadTeste(string Id, string? Name);
}
