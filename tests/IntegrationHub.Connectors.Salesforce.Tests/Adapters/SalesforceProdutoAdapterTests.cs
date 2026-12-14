using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Produtos;
using Microsoft.Extensions.DependencyInjection;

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
}
