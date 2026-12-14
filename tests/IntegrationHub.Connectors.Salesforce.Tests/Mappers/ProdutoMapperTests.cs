using IntegrationHub.Application.TransferObjects.Produtos;
using IntegrationHub.Connectors.Salesforce.ExternalModels;
using IntegrationHub.Connectors.Salesforce.Mappers;

namespace IntegrationHub.Connectors.Salesforce.Tests.Mappers;

public sealed class ProdutoMapperTests
{
    // O Salesforce manda null no campo vazio; texto vazio também sai como null.
    [Fact]
    public void DeveDeixarNulo_QuandoCodigoOuFamiliaVieremVazios()
    {
        var registro = new Product2Registro("01tgL00000WUBbZQAX", "Produto Teste 05", "", null, true);

        var produto = ProdutoMapper.ParaDto(registro);

        produto.ShouldBe(new ProdutoDto("01tgL00000WUBbZQAX", "Produto Teste 05", null, null, true));
    }

    [Fact]
    public void DeveLevarIdCatalogoPrecoESituacao_QuandoConverterOsPrecos()
    {
        var registro = new Product2Registro("01tgL00000WUBbVQAX", null, null, null, false, new RespostaConsulta<PricebookEntryRegistro>(2, true,
        [
            new PricebookEntryRegistro("01ugL000006ilavQAA", new Pricebook2Registro("Catálogo Teste"), 90.0m, true),
            new PricebookEntryRegistro("01ugL000006ilaxQAA", new Pricebook2Registro("Standard"), 105.5m, true)
        ]));

        var precos = ProdutoMapper.ParaPrecos(registro);

        precos.ShouldBe(
        [
            new PrecoProdutoDto("01ugL000006ilavQAA", "Catálogo Teste", 90.0m, true),
            new PrecoProdutoDto("01ugL000006ilaxQAA", "Standard", 105.5m, true)
        ]);
    }

    [Fact]
    public void DeveDevolverListaVazia_QuandoASubconsultaVierNula()
    {
        var registro = new Product2Registro("01tgL00000WUBbXQAX", null, null, null, false, PricebookEntries: null);

        var precos = ProdutoMapper.ParaPrecos(registro);

        precos.ShouldBeEmpty();
    }
}
