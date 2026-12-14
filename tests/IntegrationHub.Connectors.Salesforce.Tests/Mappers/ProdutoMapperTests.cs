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
}
