using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Casos;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Connectors.Salesforce.Tests.Adapters;

public sealed class SalesforceCasoAdapterTests
{
    private const string Select = "SELECT Id, CaseNumber, Subject, Status, Priority, Origin, AccountId, CreatedDate, ClosedDate FROM Case";
    private const string Ordem = "ORDER BY CreatedDate DESC, Id DESC";

    private static readonly CasoDto CasoNovo = new(
        "500gL00001naJnQQAU", "00001029", "Caso Teste 04 - Integração parada", "New", "High", "Email", "001gL00002ICAD8QAP",
        new DateTimeOffset(2026, 12, 14, 17, 43, 58, TimeSpan.Zero), null);

    // A descrição pode trazer dados pessoais: nem o SOQL a pede, nem o DTO a tem.
    [Fact]
    public async Task DeveNaoPedirADescricao_QuandoListarEObterCasos()
    {
        using var salesforce = SalesforceComCasos(CasoAberto());
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();
        var crm = escopo.ServiceProvider.GetRequiredService<ICrmCasoPort>();

        await crm.ListarAsync(null, null, 0, 21, TestContext.Current.CancellationToken);
        await crm.ObterAsync("500gL00001naJnQQAU", TestContext.Current.CancellationToken);

        salesforce.Consultas().ShouldBe(
        [
            $"{Select} {Ordem} LIMIT 21 OFFSET 0",
            $"{Select} WHERE Id = '500gL00001naJnQQAU'"
        ]);
        salesforce.Consultas().ShouldAllBe(soql => !soql.Contains("Description"));
        typeof(CasoDto).GetProperties().Select(propriedade => propriedade.Name)
            .ShouldBe(["IdCrm", "Numero", "Assunto", "Status", "Prioridade", "Origem", "ContaIdCrm", "CriadoEm", "FechadoEm"], ignoreOrder: true);
    }

    [Fact]
    public async Task DeveOrdenarDoMaisRecenteComDesempatePeloId_QuandoListarCasos()
    {
        using var salesforce = SalesforceComCasos(CasoFechado(), CasoAberto());
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var casos = await escopo.ServiceProvider.GetRequiredService<ICrmCasoPort>()
            .ListarAsync(null, null, 20, 11, TestContext.Current.CancellationToken);

        casos.Select(caso => caso.IdCrm).ShouldBe(["500gL00001naJnRQAU", "500gL00001naJnQQAU"]);
        salesforce.Consultas().ShouldHaveSingleItem().ShouldEndWith($" {Ordem} LIMIT 11 OFFSET 20");
    }

    [Fact]
    public async Task DeveFiltrarPelaConta_QuandoInformarAContaIdCrm()
    {
        using var salesforce = SalesforceComCasos(CasoAberto());
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var casos = await escopo.ServiceProvider.GetRequiredService<ICrmCasoPort>()
            .ListarAsync("001gL00002ICAD8QAP", null, 0, 21, TestContext.Current.CancellationToken);

        casos.ShouldBe([CasoNovo]);
        salesforce.Consultas().ShouldHaveSingleItem().ShouldBe($"{Select} WHERE AccountId = '001gL00002ICAD8QAP' {Ordem} LIMIT 21 OFFSET 0");
    }

    [Fact]
    public async Task DeveFiltrarPeloValorDaApi_QuandoInformarOStatus()
    {
        using var salesforce = SalesforceComCasos(CasoAberto());
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();
        var crm = escopo.ServiceProvider.GetRequiredService<ICrmCasoPort>();

        var soStatus = await crm.ListarAsync(null, "New", 0, 21, TestContext.Current.CancellationToken);
        await crm.ListarAsync("001gL00002ICAD8QAP", "New", 0, 21, TestContext.Current.CancellationToken);
        await crm.ListarAsync(" ", "  ", 0, 21, TestContext.Current.CancellationToken);

        soStatus.ShouldBe([CasoNovo]);
        salesforce.Consultas().ShouldBe(
        [
            $"{Select} WHERE Status = 'New' {Ordem} LIMIT 21 OFFSET 0",
            $"{Select} WHERE AccountId = '001gL00002ICAD8QAP' AND Status = 'New' {Ordem} LIMIT 21 OFFSET 0",
            $"{Select} {Ordem} LIMIT 21 OFFSET 0"
        ]);
    }

    // Conta sem casos, ou id de outro objeto (gravação com o id de um lead): 200 com 0 registros.
    [Fact]
    public async Task DeveDevolverListaVazia_QuandoAContaNaoTiverCasos()
    {
        using var salesforce = SalesforceComCasos();
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var casos = await escopo.ServiceProvider.GetRequiredService<ICrmCasoPort>()
            .ListarAsync("00QgL00000m8lSjUAI", null, 0, 21, TestContext.Current.CancellationToken);

        casos.ShouldBeEmpty();
        salesforce.Consultas().ShouldHaveSingleItem().ShouldBe($"{Select} WHERE AccountId = '00QgL00000m8lSjUAI' {Ordem} LIMIT 21 OFFSET 0");
    }

    [Fact]
    public async Task DeveDevolverOCaso_QuandoObterPeloId()
    {
        using var salesforce = SalesforceComCasos(CasoFechado());
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var caso = await escopo.ServiceProvider.GetRequiredService<ICrmCasoPort>()
            .ObterAsync("500gL00001naJnRQAU", TestContext.Current.CancellationToken);

        caso.ShouldBe(new CasoDto(
            "500gL00001naJnRQAU", "00001030", "Caso Teste 05 - Atualização de cadastro", "Closed", "Medium", "Web", "001gL00002ICAD8QAP",
            new DateTimeOffset(2026, 12, 14, 17, 43, 58, TimeSpan.Zero), new DateTimeOffset(2026, 12, 14, 17, 43, 58, TimeSpan.Zero)));
        salesforce.Consultas().ShouldHaveSingleItem().ShouldBe($"{Select} WHERE Id = '500gL00001naJnRQAU'");
    }

    [Fact]
    public async Task DeveDevolverNulo_QuandoNenhumCasoTiverOId()
    {
        using var salesforce = SalesforceComCasos();
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var caso = await escopo.ServiceProvider.GetRequiredService<ICrmCasoPort>()
            .ObterAsync("001gL00002ICAD8QAP", TestContext.Current.CancellationToken);

        caso.ShouldBeNull();
    }

    private static SalesforceFalso SalesforceComCasos(params object[] registros)
    {
        var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Responder("GET", "query", 200, new { totalSize = registros.Length, done = true, records = registros });

        return salesforce;
    }

    // Registros no formato gravado da org de dev, com valores inventados.
    private static object CasoAberto() => new
    {
        attributes = new { type = "Case", url = "/services/data/v68.0/sobjects/Case/500gL00001naJnQQAU" },
        Id = "500gL00001naJnQQAU",
        CaseNumber = "00001029",
        Subject = "Caso Teste 04 - Integração parada",
        Status = "New",
        Priority = "High",
        Origin = "Email",
        AccountId = "001gL00002ICAD8QAP",
        CreatedDate = "2026-12-14T17:43:58.000+0000",
        ClosedDate = (string?)null
    };

    private static object CasoFechado() => new
    {
        attributes = new { type = "Case", url = "/services/data/v68.0/sobjects/Case/500gL00001naJnRQAU" },
        Id = "500gL00001naJnRQAU",
        CaseNumber = "00001030",
        Subject = "Caso Teste 05 - Atualização de cadastro",
        Status = "Closed",
        Priority = "Medium",
        Origin = "Web",
        AccountId = "001gL00002ICAD8QAP",
        CreatedDate = "2026-12-14T17:43:58.000+0000",
        ClosedDate = "2026-12-14T17:43:58.000+0000"
    };
}
