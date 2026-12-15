using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Leads;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Connectors.Salesforce.Tests.Adapters;

public sealed class SalesforceLeadAdapterTests
{
    private const string Select = "SELECT Id, Name, Company, Email, Phone, Status, LeadSource, CreatedDate FROM Lead";

    private static readonly LeadDto LaraTeste = new(
        "00QgL00000m8lSjUAI", "Lara Teste", "Empresa Teste A", "lara.teste@example.com", "+55 11 5555-0300",
        "Open - Not Contacted", "Web", new DateTimeOffset(2026, 12, 9, 16, 21, 33, TimeSpan.Zero));

    [Fact]
    public async Task DeveOrdenarPorNomeEId_QuandoListarLeads()
    {
        using var salesforce = SalesforceComLeads(Lead("00QgL00000m8lSlUAI", "Nina Ficticia"), Lead("00QgL00000m8lSmUAI", "Otavio Amostra"));
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var leads = await escopo.ServiceProvider.GetRequiredService<ICrmLeadPort>()
            .ListarAsync(null, null, 2, 3, TestContext.Current.CancellationToken);

        leads.Select(lead => lead.Nome).ShouldBe(["Nina Ficticia", "Otavio Amostra"]);
        salesforce.Consultas().ShouldHaveSingleItem().ShouldEndWith(" ORDER BY Name, Id LIMIT 3 OFFSET 2");
    }

    [Fact]
    public async Task DeveFiltrarPeloComecoDoNome_QuandoInformarONome()
    {
        using var salesforce = SalesforceComLeads(LeadLara());
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var leads = await escopo.ServiceProvider.GetRequiredService<ICrmLeadPort>()
            .ListarAsync("Lara", null, 0, 21, TestContext.Current.CancellationToken);

        leads.ShouldBe([LaraTeste]);
        salesforce.Consultas().ShouldHaveSingleItem().ShouldBe($"{Select} WHERE Name LIKE 'Lara%' ORDER BY Name, Id LIMIT 21 OFFSET 0");
    }

    [Fact]
    public async Task DeveFiltrarPeloValorDaApi_QuandoInformarOStatus()
    {
        using var salesforce = SalesforceComLeads(LeadLara());
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var leads = await escopo.ServiceProvider.GetRequiredService<ICrmLeadPort>()
            .ListarAsync(null, "Open - Not Contacted", 0, 21, TestContext.Current.CancellationToken);

        leads.ShouldBe([LaraTeste]);
        salesforce.Consultas().ShouldHaveSingleItem().ShouldBe($"{Select} WHERE Status = 'Open - Not Contacted' ORDER BY Name, Id LIMIT 21 OFFSET 0");
    }

    // Só os valores mudam: campos, operadores e ordem são os do código, e o filtro vazio ou só com espaços some.
    [Fact]
    public async Task DeveMontarOSoqlComCamposFiltrosEOrdemFixos_QuandoListarComEOSemFiltros()
    {
        using var salesforce = SalesforceComLeads();
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();
        var crm = escopo.ServiceProvider.GetRequiredService<ICrmLeadPort>();
        var cancellationToken = TestContext.Current.CancellationToken;

        await crm.ListarAsync(null, null, 0, 21, cancellationToken);
        await crm.ListarAsync("  ", "", 20, 11, cancellationToken);
        await crm.ListarAsync("lara", "Open - Not Contacted", 0, 3, cancellationToken);
        await crm.ListarAsync("O'Brien%_\\", "Working\n- Contacted", 2000, 101, cancellationToken);

        salesforce.Consultas().ShouldBe(
        [
            $"{Select} ORDER BY Name, Id LIMIT 21 OFFSET 0",
            $"{Select} ORDER BY Name, Id LIMIT 11 OFFSET 20",
            $"{Select} WHERE Name LIKE 'lara%' AND Status = 'Open - Not Contacted' ORDER BY Name, Id LIMIT 3 OFFSET 0",
            $"{Select} WHERE Name LIKE 'O\\'Brien\\%\\_\\\\%' AND Status = 'Working\\n- Contacted' ORDER BY Name, Id LIMIT 101 OFFSET 2000"
        ]);
    }

    [Fact]
    public async Task DeveDevolverOLead_QuandoObterPeloId()
    {
        using var salesforce = SalesforceComLeads(LeadLara());
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var lead = await escopo.ServiceProvider.GetRequiredService<ICrmLeadPort>()
            .ObterAsync("00QgL00000m8lSjUAI", TestContext.Current.CancellationToken);

        lead.ShouldBe(LaraTeste);
        salesforce.Consultas().ShouldHaveSingleItem().ShouldBe($"{Select} WHERE Id = '00QgL00000m8lSjUAI'");
    }

    // A org responde 200 com 0 registros para id que não existe ou de outro objeto (gravação com o id de uma conta).
    [Fact]
    public async Task DeveDevolverNulo_QuandoNenhumLeadTiverOId()
    {
        using var salesforce = SalesforceComLeads();
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var lead = await escopo.ServiceProvider.GetRequiredService<ICrmLeadPort>()
            .ObterAsync("001gL00002ICAD8QAP", TestContext.Current.CancellationToken);

        lead.ShouldBeNull();
        salesforce.Consultas().ShouldHaveSingleItem().ShouldBe($"{Select} WHERE Id = '001gL00002ICAD8QAP'");
    }

    private static SalesforceFalso SalesforceComLeads(params object[] registros)
    {
        var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Responder("GET", "query", 200, new { totalSize = registros.Length, done = true, records = registros });

        return salesforce;
    }

    // Registros no formato gravado da org de dev, com valores inventados.
    private static object LeadLara() => new
    {
        attributes = new { type = "Lead", url = "/services/data/v68.0/sobjects/Lead/00QgL00000m8lSjUAI" },
        Id = "00QgL00000m8lSjUAI",
        Name = "Lara Teste",
        Company = "Empresa Teste A",
        Email = "lara.teste@example.com",
        Phone = "+55 11 5555-0300",
        Status = "Open - Not Contacted",
        LeadSource = "Web",
        CreatedDate = "2026-12-09T16:21:33.000+0000"
    };

    private static object Lead(string id, string nome) => new
    {
        attributes = new { type = "Lead", url = $"/services/data/v68.0/sobjects/Lead/{id}" },
        Id = id,
        Name = nome,
        Company = "Empresa Teste C",
        Email = "contato@example.com",
        Phone = "+55 11 5555-0320",
        Status = "Open - Not Contacted",
        LeadSource = "Partner Referral",
        CreatedDate = "2026-12-09T16:21:33.000+0000"
    };
}
