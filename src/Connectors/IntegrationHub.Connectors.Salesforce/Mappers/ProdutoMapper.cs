using IntegrationHub.Application.TransferObjects.Produtos;
using IntegrationHub.Connectors.Salesforce.ExternalModels;

namespace IntegrationHub.Connectors.Salesforce.Mappers;

public static class ProdutoMapper
{
    public static ProdutoDto ParaDto(Product2Registro registro) =>
        new(registro.Id, Vazio(registro.Name), Vazio(registro.ProductCode), Vazio(registro.Family), registro.IsActive);

    // Campo vazio no Salesforce sai como null.
    private static string? Vazio(string? valor) => string.IsNullOrEmpty(valor) ? null : valor;
}
