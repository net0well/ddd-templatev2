using IntegrationHub.Application.TransferObjects.Produtos;
using IntegrationHub.Connectors.Salesforce.ExternalModels;

namespace IntegrationHub.Connectors.Salesforce.Mappers;

public static class ProdutoMapper
{
    public static ProdutoDto ParaDto(Product2Registro registro) =>
        new(registro.Id, Vazio(registro.Name), Vazio(registro.ProductCode), Vazio(registro.Family), registro.IsActive);

    // Sem entrada ativa em catálogo ativo, a subconsulta vem null: a lista fica vazia.
    public static IReadOnlyList<PrecoProdutoDto> ParaPrecos(Product2Registro registro) =>
        (registro.PricebookEntries?.Records ?? [])
            .Select(entrada => new PrecoProdutoDto(entrada.Id, Vazio(entrada.Pricebook2?.Name), entrada.UnitPrice, entrada.IsActive))
            .ToList();

    // Campo vazio no Salesforce sai como null.
    private static string? Vazio(string? valor) => string.IsNullOrEmpty(valor) ? null : valor;
}
