using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Produtos;
using IntegrationHub.Connectors.Salesforce.Adapters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IntegrationHub.Connectors.Salesforce.Tests.Adapters;

public sealed class SalesforceProdutoAdapterTests
{
    private const string Select = "SELECT Id, Name, ProductCode, Family, IsActive FROM Product2";

    [Fact]
    public async Task DeveOrdenarPorNomeEId_QuandoListarProdutos()
    {
        using var salesforce = SalesforceComRegistros(
            Produto("01tgL00000WUBbVQAX", "Produto Teste 01", "PT-01", "Equipamentos", true),
            Produto("01tgL00000WUBbYQAX", "Produto Teste 04", "PT-04", "Serviços", false));
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var produtos = await escopo.ServiceProvider.GetRequiredService<ICrmProdutoPort>()
            .ListarAsync(null, null, 0, 21, TestContext.Current.CancellationToken);

        produtos.ShouldBe(
        [
            new ProdutoDto("01tgL00000WUBbVQAX", "Produto Teste 01", "PT-01", "Equipamentos", true),
            new ProdutoDto("01tgL00000WUBbYQAX", "Produto Teste 04", "PT-04", "Serviços", false)
        ]);
        salesforce.Consultas().ShouldHaveSingleItem().ShouldBe($"{Select} ORDER BY Name, Id LIMIT 21 OFFSET 0");
    }

    [Fact]
    public async Task DeveFiltrarPeloComecoDoNome_QuandoInformarONome()
    {
        using var salesforce = SalesforceComRegistros(Produto("01tgL00000WUBbVQAX", "Produto Teste 01", "PT-01", "Equipamentos", true));
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();
        var crm = escopo.ServiceProvider.GetRequiredService<ICrmProdutoPort>();

        var produtos = await crm.ListarAsync("prod", null, 0, 21, TestContext.Current.CancellationToken);
        await crm.ListarAsync("  ", null, 40, 21, TestContext.Current.CancellationToken);
        await crm.ListarAsync("10%_off", null, 0, 21, TestContext.Current.CancellationToken);

        produtos.Select(produto => produto.Nome).ShouldBe(["Produto Teste 01"]);
        salesforce.Consultas().ShouldBe(
        [
            $"{Select} WHERE Name LIKE 'prod%' ORDER BY Name, Id LIMIT 21 OFFSET 0",
            $"{Select} ORDER BY Name, Id LIMIT 21 OFFSET 40",
            $"{Select} WHERE Name LIKE '10\\%\\_off%' ORDER BY Name, Id LIMIT 21 OFFSET 0"
        ]);
    }

    [Fact]
    public async Task DeveFiltrarPelaSituacao_QuandoInformarAtivo()
    {
        using var salesforce = SalesforceComRegistros();
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();
        var crm = escopo.ServiceProvider.GetRequiredService<ICrmProdutoPort>();
        var cancellationToken = TestContext.Current.CancellationToken;

        await crm.ListarAsync(null, true, 0, 21, cancellationToken);
        await crm.ListarAsync(null, false, 0, 21, cancellationToken);
        await crm.ListarAsync(null, null, 0, 21, cancellationToken);
        await crm.ListarAsync("produto teste", true, 0, 21, cancellationToken);

        salesforce.Consultas().ShouldBe(
        [
            $"{Select} WHERE IsActive = true ORDER BY Name, Id LIMIT 21 OFFSET 0",
            $"{Select} WHERE IsActive = false ORDER BY Name, Id LIMIT 21 OFFSET 0",
            $"{Select} ORDER BY Name, Id LIMIT 21 OFFSET 0",
            $"{Select} WHERE Name LIKE 'produto teste%' AND IsActive = true ORDER BY Name, Id LIMIT 21 OFFSET 0"
        ]);
    }

    // O detalhe traz o produto ativo ou inativo (gravação de um produto inativo).
    [Fact]
    public async Task DeveDevolverOProdutoInativo_QuandoObterPeloId()
    {
        using var salesforce = SalesforceComRegistros(Produto("01tgL00000WUBbYQAX", "Produto Teste 04", "PT-04", "Serviços", false));
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var produto = await escopo.ServiceProvider.GetRequiredService<ICrmProdutoPort>()
            .ObterAsync("01tgL00000WUBbYQAX", TestContext.Current.CancellationToken);

        produto.ShouldBe(new ProdutoDto("01tgL00000WUBbYQAX", "Produto Teste 04", "PT-04", "Serviços", false));
        salesforce.Consultas().ShouldHaveSingleItem().ShouldBe($"{Select} WHERE Id = '01tgL00000WUBbYQAX'");
    }

    [Fact]
    public async Task DeveDevolverNulo_QuandoNenhumProdutoTiverOId()
    {
        using var salesforce = SalesforceComRegistros();
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var produto = await escopo.ServiceProvider.GetRequiredService<ICrmProdutoPort>()
            .ObterAsync("001gL00002ICAD8QAP", TestContext.Current.CancellationToken);

        produto.ShouldBeNull();
    }

    [Fact]
    public async Task DeveOrdenarPeloCatalogoComDesempatePeloId_QuandoListarPrecos()
    {
        using var salesforce = SalesforceComRegistros(ProdutoComPrecos("01tgL00000WUBbVQAX", true,
            Entrada("01ugL000006ilavQAA", "Catálogo Teste", 90.0m), Entrada("01ugL000006ilaxQAA", "Standard", 105.0m)));
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var precos = await escopo.ServiceProvider.GetRequiredService<ICrmProdutoPort>()
            .ListarPrecosAsync("01tgL00000WUBbVQAX", TestContext.Current.CancellationToken);

        precos.ShouldBe(
        [
            new PrecoProdutoDto("01ugL000006ilavQAA", "Catálogo Teste", 90.0m, true),
            new PrecoProdutoDto("01ugL000006ilaxQAA", "Standard", 105.0m, true)
        ]);
        salesforce.Consultas().ShouldHaveSingleItem().ShouldContain("FROM PricebookEntries WHERE IsActive = true AND Pricebook2.IsActive = true ORDER BY Pricebook2.Name, Id)");
    }

    [Fact]
    public async Task DevePedirSoEntradasECatalogosAtivos_QuandoListarPrecos()
    {
        using var salesforce = SalesforceComRegistros(ProdutoComPrecos("01tgL00000WUBbWQAX", true, Entrada("01ugL000006ilayQAA", "Standard", 210.0m)));
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var precos = await escopo.ServiceProvider.GetRequiredService<ICrmProdutoPort>()
            .ListarPrecosAsync("01tgL00000WUBbWQAX", TestContext.Current.CancellationToken);

        precos.ShouldBe([new PrecoProdutoDto("01ugL000006ilayQAA", "Standard", 210.0m, true)]);
        var soql = salesforce.Consultas().ShouldHaveSingleItem();
        soql.ShouldContain(" WHERE IsActive = true AND Pricebook2.IsActive = true ");
        soql.ShouldNotContain("IsActive = false");
    }

    // Gravação de um produto sem preço: a org manda PricebookEntries null.
    [Fact]
    public async Task DeveDevolverListaVazia_QuandoOProdutoNaoTiverEntradaAtiva()
    {
        using var salesforce = SalesforceComRegistros(new
        {
            attributes = new { type = "Product2", url = "/services/data/v68.0/sobjects/Product2/01tgL00000WUBbXQAX" },
            Id = "01tgL00000WUBbXQAX",
            PricebookEntries = (object?)null
        });
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var precos = await escopo.ServiceProvider.GetRequiredService<ICrmProdutoPort>()
            .ListarPrecosAsync("01tgL00000WUBbXQAX", TestContext.Current.CancellationToken);

        precos.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveFazerUmaChamadaSoComASubconsulta_QuandoListarPrecos()
    {
        using var salesforce = SalesforceComRegistros(ProdutoComPrecos("01tgL00000WUBbVQAX", true, Entrada("01ugL000006ilavQAA", "Catálogo Teste", 90.0m)));
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        await escopo.ServiceProvider.GetRequiredService<ICrmProdutoPort>()
            .ListarPrecosAsync("01tgL00000WUBbVQAX", TestContext.Current.CancellationToken);

        salesforce.ChamadasApi().ShouldHaveSingleItem().Path.ShouldBe(SalesforceFalso.CaminhoDaApi + "query");
        salesforce.Consultas().ShouldHaveSingleItem().ShouldBe(
            "SELECT Id, (SELECT Id, Pricebook2.Name, UnitPrice, IsActive FROM PricebookEntries WHERE IsActive = true AND Pricebook2.IsActive = true " +
            "ORDER BY Pricebook2.Name, Id) FROM Product2 WHERE Id = '01tgL00000WUBbVQAX'");
    }

    // Produto que não existe ou id de outro objeto (gravação com o id de uma conta): 0 registros.
    [Fact]
    public async Task DeveDevolverNulo_QuandoOProdutoDosPrecosNaoExistir()
    {
        using var salesforce = SalesforceComRegistros();
        using var host = salesforce.CriarHost();
        using var escopo = host.Services.CreateScope();

        var precos = await escopo.ServiceProvider.GetRequiredService<ICrmProdutoPort>()
            .ListarPrecosAsync("001gL00002ICAD8QAP", TestContext.Current.CancellationToken);

        precos.ShouldBeNull();
    }

    [Fact]
    public async Task DeveDevolverOQueVeioComWarning_QuandoASubconsultaVierIncompleta()
    {
        var logs = new ColetorLogs();
        using var salesforce = SalesforceComRegistros(ProdutoComPrecos("01tgL00000WUBbVQAX", false, Entrada("01ugL000006ilavQAA", "Catálogo Teste", 90.0m)));
        using var host = salesforce.CriarHost(logs);
        using var escopo = host.Services.CreateScope();

        var precos = await escopo.ServiceProvider.GetRequiredService<ICrmProdutoPort>()
            .ListarPrecosAsync("01tgL00000WUBbVQAX", TestContext.Current.CancellationToken);

        precos.ShouldBe([new PrecoProdutoDto("01ugL000006ilavQAA", "Catálogo Teste", 90.0m, true)]);
        var aviso = logs.Da<SalesforceProdutoAdapter>().ShouldHaveSingleItem();
        aviso.Nivel.ShouldBe(LogLevel.Warning);
        aviso.Texto.ShouldStartWith(
            "Os preços do produto 01tgL00000WUBbVQAX vieram incompletos do Salesforce (1 entradas); o conector devolve só as que vieram.");
        aviso.Texto.ShouldNotContain("Catálogo Teste");
        aviso.Texto.ShouldNotContain("90");
        salesforce.ChamadasApi().Count.ShouldBe(1);
    }

    private static SalesforceFalso SalesforceComRegistros(params object[] registros)
    {
        var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken("token-de-teste");
        salesforce.Responder("GET", "query", 200, new { totalSize = registros.Length, done = true, records = registros });

        return salesforce;
    }

    // Registro no formato gravado da org de dev, com valores inventados.
    private static object Produto(string id, string nome, string codigo, string familia, bool ativo) => new
    {
        attributes = new { type = "Product2", url = $"/services/data/v68.0/sobjects/Product2/{id}" },
        Id = id,
        Name = nome,
        ProductCode = codigo,
        Family = familia,
        IsActive = ativo
    };

    // Na consulta de preços o produto vem só com o Id e a subconsulta.
    private static object ProdutoComPrecos(string id, bool completa, params object[] entradas) => new
    {
        attributes = new { type = "Product2", url = $"/services/data/v68.0/sobjects/Product2/{id}" },
        Id = id,
        PricebookEntries = new { totalSize = completa ? entradas.Length : entradas.Length + 250, done = completa, records = entradas }
    };

    private static object Entrada(string id, string catalogo, decimal preco) => new
    {
        attributes = new { type = "PricebookEntry", url = $"/services/data/v68.0/sobjects/PricebookEntry/{id}" },
        Id = id,
        Pricebook2 = new { attributes = new { type = "Pricebook2", url = "/services/data/v68.0/sobjects/Pricebook2/01sgL00000ALLV7QAP" }, Name = catalogo },
        UnitPrice = preco,
        IsActive = true
    };
}
