using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Produtos;
using IntegrationHub.Connectors.Salesforce.ExternalModels;
using IntegrationHub.Connectors.Salesforce.Helpers;
using IntegrationHub.Connectors.Salesforce.Http;
using IntegrationHub.Connectors.Salesforce.Mappers;

namespace IntegrationHub.Connectors.Salesforce.Adapters;

// Campos, filtros e ordem fixos; os valores de quem chama só entram pelo SoqlHelper.
public sealed class SalesforceProdutoAdapter(SalesforceClient cliente) : ICrmProdutoPort, IInjectScoped
{
    private const string Campos = "Id, Name, ProductCode, Family, IsActive";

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
}
