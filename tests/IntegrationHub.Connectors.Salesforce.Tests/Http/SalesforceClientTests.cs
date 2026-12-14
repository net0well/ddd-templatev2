using System.Text.Json;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.TransferObjects.Common;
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

    [Fact]
    public async Task DeveAtualizarComUmPatchSoComOsCamposPreenchidos_QuandoOSalesforceResponder204()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Responder("PATCH", "sobjects/Contact/003gL00001MkfZHQAZ", 204);
        using var host = salesforce.CriarHost();
        var cliente = host.Services.GetRequiredService<SalesforceClient>();

        var resultado = await cliente.AtualizarAsync(
            "Contact", "003gL00001MkfZHQAZ", new ContatoTeste(null, "+55 11 5555-0100", null), TestContext.Current.CancellationToken);

        resultado.ShouldBe(ResultadoAtualizacaoRegistroDto.Atualizado);
        var chamada = salesforce.ChamadasApi().ShouldHaveSingleItem();
        chamada.Method.ShouldBe("PATCH");
        chamada.Path.ShouldBe(SalesforceFalso.CaminhoDaApi + "sobjects/Contact/003gL00001MkfZHQAZ");
        SalesforceFalso.Cabecalho(chamada, "Content-Type").ShouldStartWith("application/json");
        var corpo = chamada.Body.ShouldNotBeNull();
        var propriedades = JsonDocument.Parse(corpo).RootElement.EnumerateObject().ToList();
        propriedades.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            propriedade => propriedade.Name.ShouldBe("phone", StringCompareShould.IgnoreCase),
            propriedade => propriedade.Value.GetString().ShouldBe("+55 11 5555-0100"));
        corpo.ShouldNotContain("null");
    }

    // O Salesforce responde 404 para id que não existe, registro na lixeira ou id de outro objeto.
    [Theory]
    [InlineData("NOT_FOUND")]
    [InlineData("ENTITY_IS_DELETED")]
    [InlineData("INVALID_CROSS_REFERENCE_KEY")]
    public async Task DeveDevolverNaoEncontrado_QuandoOPatchDer404(string codigo)
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Responder("PATCH", "sobjects/Contact/001gL00002ICAD8QAP", 404, new[] { new { errorCode = codigo, message = "The requested resource does not exist" } });
        using var host = salesforce.CriarHost();
        var cliente = host.Services.GetRequiredService<SalesforceClient>();

        var resultado = await cliente.AtualizarAsync(
            "Contact", "001gL00002ICAD8QAP", new ContatoTeste(null, null, "Comprador"), TestContext.Current.CancellationToken);

        resultado.ShouldBe(ResultadoAtualizacaoRegistroDto.NaoEncontrado);
        salesforce.ChamadasApi().Count.ShouldBe(1);
    }

    [Fact]
    public async Task DeveDevolverARecusaComCadaErro_QuandoOPatchDer400()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Responder("PATCH", "sobjects/Contact/003gL00001MkfZHQAZ", 400, new object[]
        {
            new { message = "Email: invalid email address: nao-e-um-email", errorCode = "INVALID_EMAIL_ADDRESS", fields = new[] { "Email" } },
            new { message = "O cargo precisa ser preenchido.", errorCode = "FIELD_CUSTOM_VALIDATION_EXCEPTION", fields = Array.Empty<string>() }
        });
        using var host = salesforce.CriarHost();
        var cliente = host.Services.GetRequiredService<SalesforceClient>();

        var resultado = await cliente.AtualizarAsync(
            "Contact", "003gL00001MkfZHQAZ", new ContatoTeste("nao-e-um-email", null, null), TestContext.Current.CancellationToken);

        resultado.ShouldBe(ResultadoAtualizacaoRegistroDto.Recusado(
            "INVALID_EMAIL_ADDRESS: Email: invalid email address: nao-e-um-email; FIELD_CUSTOM_VALIDATION_EXCEPTION: O cargo precisa ser preenchido."));
        salesforce.ChamadasApi().Count.ShouldBe(1);
    }

    [Fact]
    public async Task DeveFalharSemOCorpo_QuandoOPatchForNegadoOuOTokenRenovadoForRecusado()
    {
        using var negado = new SalesforceFalso();
        negado.ResponderAoToken("token-de-teste");
        negado.Responder("PATCH", "sobjects/Contact/003gL00001MkfZHQAZ", 403, new[] { new { message = "insufficient access rights on object id", errorCode = "INSUFFICIENT_ACCESS" } });
        using var tokenRecusado = new SalesforceFalso();
        tokenRecusado.ResponderAoTokenEmSequencia("token-vencido", "token-novo");
        tokenRecusado.Responder("PATCH", "sobjects/Contact/003gL00001MkfZHQAZ", 401, new[] { new { message = "Session expired or invalid", errorCode = "INVALID_SESSION_ID" } });
        using var hostNegado = negado.CriarHost();
        using var hostDoToken = tokenRecusado.CriarHost();
        var campos = new ContatoTeste(null, null, "Comprador");

        var falhaNegada = await Should.ThrowAsync<InvalidOperationException>(() => hostNegado.Services.GetRequiredService<SalesforceClient>()
            .AtualizarAsync("Contact", "003gL00001MkfZHQAZ", campos, TestContext.Current.CancellationToken));
        var falhaNoToken = await Should.ThrowAsync<InvalidOperationException>(() => hostDoToken.Services.GetRequiredService<SalesforceClient>()
            .AtualizarAsync("Contact", "003gL00001MkfZHQAZ", campos, TestContext.Current.CancellationToken));

        falhaNegada.Message.ShouldBe("O Salesforce negou a chamada (INSUFFICIENT_ACCESS).");
        falhaNegada.ToString().ShouldNotContain("insufficient access rights");
        falhaNoToken.Message.ShouldBe("O Salesforce recusou o token do conector depois de renová-lo.");
        tokenRecusado.ChamadasApi().Count.ShouldBe(2);
        tokenRecusado.ChamadasApi().Select(chamada => chamada.Body).Distinct().ShouldHaveSingleItem().ShouldNotBeNull().ShouldContain("Comprador");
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

    private sealed record ContatoTeste(string? Email, string? Phone, string? Title);
}
