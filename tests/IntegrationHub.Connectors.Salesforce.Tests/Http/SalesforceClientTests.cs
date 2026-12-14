using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Connectors.Salesforce.Http;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Connectors.Salesforce.Tests.Http;

public sealed class SalesforceClientTests
{
    private const string Soql = """SELECT Id, Name, CreatedDate FROM Lead WHERE Name LIKE 'O\'Brien\%%' ORDER BY Name, Id LIMIT 3 OFFSET 2""";

    [Fact]
    public async Task DeveDevolverOsRegistros_QuandoAConsultaDer200()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Responder("GET", "query", 200, new
        {
            totalSize = 2,
            done = true,
            records = new[]
            {
                Lead("00QgL00000m8lSlUAI", "Nina Ficticia"),
                Lead("00QgL00000m8lSmUAI", "Otavio Amostra")
            }
        });
        using var host = salesforce.CriarHost();
        var cliente = host.Services.GetRequiredService<SalesforceClient>();

        var registros = await cliente.ConsultarAsync<LeadTeste>(Soql, TestContext.Current.CancellationToken);

        registros.ShouldBe(
        [
            new LeadTeste("00QgL00000m8lSlUAI", "Nina Ficticia", "2026-12-09T16:21:33.000+0000"),
            new LeadTeste("00QgL00000m8lSmUAI", "Otavio Amostra", "2026-12-09T16:21:33.000+0000")
        ]);
        var chamada = salesforce.ChamadasApi().ShouldHaveSingleItem();
        chamada.Method.ShouldBe("GET");
        chamada.Path.ShouldBe(SalesforceFalso.CaminhoDaApi + "query");
        chamada.RawQuery.ShouldBe("?q=" + Uri.EscapeDataString(Soql));
        SalesforceFalso.Cabecalho(chamada, "Authorization").ShouldBe("Bearer token-de-teste");
    }

    // A mensagem do 400 traz o texto do SOQL (gravação da org de dev); só o código entra na exceção.
    [Fact]
    public async Task DeveRecusarSoComOCodigo_QuandoAConsultaDer400()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Responder("GET", "query", 400, new[]
        {
            new
            {
                message = "\nSELECT Id, Name FROM Lead WHERE Name LIKE 'O\\'Brien%' ORDER BY Name, Id LIMIT 21 OFFSET 2001\n ^\nERROR at Row:1:Column:80\nMaximum SOQL offset allowed for apiName Lead is 2000",
                errorCode = "NUMBER_OUTSIDE_VALID_RANGE"
            }
        });
        using var host = salesforce.CriarHost();
        var cliente = host.Services.GetRequiredService<SalesforceClient>();

        var falha = await Should.ThrowAsync<InvalidOperationException>(() =>
            cliente.ConsultarAsync<LeadTeste>(Soql, TestContext.Current.CancellationToken));

        falha.Message.ShouldBe("O Salesforce recusou a consulta (NUMBER_OUTSIDE_VALID_RANGE).");
        falha.ToString().ShouldNotContain("SELECT");
        falha.ToString().ShouldNotContain("O'Brien");
        falha.ToString().ShouldNotContain("Maximum SOQL offset");
    }

    [Fact]
    public async Task DeveFalharComOErroDoToken_QuandoOSalesforceRecusarTambemOTokenRenovado()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoTokenEmSequencia("token-vencido", "token-novo");
        salesforce.Responder("GET", "query", 401, new[] { new { message = "Session expired or invalid", errorCode = "INVALID_SESSION_ID" } });
        using var host = salesforce.CriarHost();
        var cliente = host.Services.GetRequiredService<SalesforceClient>();

        var falha = await Should.ThrowAsync<InvalidOperationException>(() =>
            cliente.ConsultarAsync<LeadTeste>(Soql, TestContext.Current.CancellationToken));

        falha.Message.ShouldBe("O Salesforce recusou o token do conector depois de renová-lo.");
        falha.ToString().ShouldNotContain("Session expired or invalid");
        salesforce.ChamadasApi().Count.ShouldBe(2);
        salesforce.ChamadasAoToken().Count.ShouldBe(2);
    }

    [Fact]
    public async Task DeveFalharComOCodigo_QuandoOSalesforceNegarAConsulta()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Responder("GET", "query", 403, new[] { new { message = "insufficient access rights on object id", errorCode = "INSUFFICIENT_ACCESS" } });
        using var host = salesforce.CriarHost();
        var cliente = host.Services.GetRequiredService<SalesforceClient>();

        var falha = await Should.ThrowAsync<InvalidOperationException>(() =>
            cliente.ConsultarAsync<LeadTeste>(Soql, TestContext.Current.CancellationToken));

        falha.Message.ShouldBe("O Salesforce negou a chamada (INSUFFICIENT_ACCESS).");
        falha.ToString().ShouldNotContain("insufficient access rights");
        salesforce.ChamadasApi().Count.ShouldBe(1);
    }

    [Fact]
    public async Task DeveFalharComOStatus_QuandoOSalesforceResponderOutroStatus()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Responder("GET", "query", 404, new[] { new { message = "The requested resource does not exist", errorCode = "NOT_FOUND" } });
        using var host = salesforce.CriarHost();
        var cliente = host.Services.GetRequiredService<SalesforceClient>();

        var falha = await Should.ThrowAsync<InvalidOperationException>(() =>
            cliente.ConsultarAsync<LeadTeste>(Soql, TestContext.Current.CancellationToken));

        falha.Message.ShouldBe("O Salesforce respondeu com o status 404.");
        falha.ToString().ShouldNotContain("The requested resource does not exist");
    }

    // A falha do pedido de token e a cota esgotada passam pelo handler de fora antes de chegar à tradução do cliente.
    [Fact]
    public async Task DeveFalharComIndisponibilidade_QuandoOTokenFalharOuACotaAcabar()
    {
        using var tokenComErro = new SalesforceFalso();
        tokenComErro.ResponderAoTokenComStatus(500, new { error = "server_error" });
        using var cotaEsgotada = new SalesforceFalso();
        cotaEsgotada.ResponderAoToken("token-de-teste");
        cotaEsgotada.Responder("GET", "query", 403, new[] { new { message = "TotalRequests Limit exceeded.", errorCode = "REQUEST_LIMIT_EXCEEDED" } });
        using var hostDoToken = tokenComErro.CriarHost();
        using var hostDaCota = cotaEsgotada.CriarHost();

        var falhaNoToken = await Should.ThrowAsync<ServiceUnavailableException>(() =>
            hostDoToken.Services.GetRequiredService<SalesforceClient>().ConsultarAsync<LeadTeste>(Soql, TestContext.Current.CancellationToken));
        var falhaNaCota = await Should.ThrowAsync<ServiceUnavailableException>(() =>
            hostDaCota.Services.GetRequiredService<SalesforceClient>().ConsultarAsync<LeadTeste>(Soql, TestContext.Current.CancellationToken));

        foreach (var falha in new[] { falhaNoToken, falhaNaCota })
        {
            falha.Codigo.ShouldBe("comum.salesforce_indisponivel");
            falha.Message.ShouldBe("Não foi possível falar com o Salesforce. Tente de novo em alguns minutos.");
        }
        tokenComErro.ChamadasApi().ShouldBeEmpty();
    }

    // Registro no formato gravado da org de dev, com valores inventados.
    private static object Lead(string id, string nome) => new
    {
        attributes = new { type = "Lead", url = $"/services/data/v68.0/sobjects/Lead/{id}" },
        Id = id,
        Name = nome,
        CreatedDate = "2026-12-09T16:21:33.000+0000"
    };

    private sealed record LeadTeste(string Id, string? Name, string? CreatedDate);
}
