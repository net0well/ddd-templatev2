using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Produtos;
using IntegrationHub.Connectors.Salesforce.ExternalModels;
using IntegrationHub.Connectors.Salesforce.Helpers;
using IntegrationHub.Connectors.Salesforce.Http;
using IntegrationHub.Connectors.Salesforce.Mappers;
using Microsoft.Extensions.Logging;

namespace IntegrationHub.Connectors.Salesforce.Adapters;

// Campos, filtros e ordem fixos; os valores de quem chama só entram pelo SoqlHelper.
public sealed class SalesforceProdutoAdapter(SalesforceClient cliente, ILogger<SalesforceProdutoAdapter> logger)
    : ICrmProdutoPort, IInjectScoped
{
    private const string Campos = "Id, Name, ProductCode, Family, IsActive";

    // O produto e as entradas de preço numa chamada só, pela relação filha PricebookEntries.
    private const string CamposPrecos =
        "Id, (SELECT Id, Pricebook2.Name, UnitPrice, IsActive FROM PricebookEntries " +
        "WHERE IsActive = true AND Pricebook2.IsActive = true ORDER BY Pricebook2.Name, Id)";

    public async Task<IReadOnlyList<ProdutoDto>> ListarAsync(
        string? nome, bool? ativo, int pular, int quantidade, CancellationToken cancellationToken)
    {
        var filtros = new List<string>();
        if (!string.IsNullOrWhiteSpace(nome))
            filtros.Add($"Name LIKE {SoqlHelper.ComecaCom(nome)}");
        if (ativo is not null)
            filtros.Add($"IsActive = {SoqlHelper.Booleano(ativo.Value)}");

        var onde = filtros.Count == 0 ? string.Empty : $" WHERE {string.Join(" AND ", filtros)}";
        var soql = $"SELECT {Campos} FROM Product2{onde} ORDER BY Name, Id LIMIT {quantidade} OFFSET {pular}";

        var registros = await cliente.ConsultarAsync<Product2Registro>(soql, cancellationToken);
        return registros.Select(ProdutoMapper.ParaDto).ToList();
    }

    public async Task<ProdutoDto?> ObterAsync(string idCrm, CancellationToken cancellationToken)
    {
        var soql = $"SELECT {Campos} FROM Product2 WHERE Id = {SoqlHelper.Texto(idCrm)}";

        var registros = await cliente.ConsultarAsync<Product2Registro>(soql, cancellationToken);
        return registros.Select(ProdutoMapper.ParaDto).FirstOrDefault();
    }

    public async Task<IReadOnlyList<PrecoProdutoDto>?> ListarPrecosAsync(string produtoIdCrm, CancellationToken cancellationToken)
    {
        var soql = $"SELECT {CamposPrecos} FROM Product2 WHERE Id = {SoqlHelper.Texto(produtoIdCrm)}";

        var produto = (await cliente.ConsultarAsync<Product2Registro>(soql, cancellationToken)).FirstOrDefault();
        if (produto is null)
            return null;

        // Centenas de preços ativos num produto são improváveis: a lista segue com o que veio, sem buscar o resto.
        if (produto.PricebookEntries is { Done: false } entradas)
            logger.LogWarning(
                "Os preços do produto {IdCrm} vieram incompletos do Salesforce ({Quantidade} entradas); o conector devolve só as que vieram.",
                produto.Id, entradas.Records.Count);

        return ProdutoMapper.ParaPrecos(produto);
    }
}
