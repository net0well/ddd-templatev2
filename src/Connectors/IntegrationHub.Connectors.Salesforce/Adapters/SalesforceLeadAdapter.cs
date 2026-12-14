using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Leads;
using IntegrationHub.Connectors.Salesforce.ExternalModels;
using IntegrationHub.Connectors.Salesforce.Helpers;
using IntegrationHub.Connectors.Salesforce.Http;
using IntegrationHub.Connectors.Salesforce.Mappers;

namespace IntegrationHub.Connectors.Salesforce.Adapters;

// Campos, filtros e ordem fixos; os valores de quem chama só entram pelo SoqlHelper.
public sealed class SalesforceLeadAdapter(SalesforceClient cliente) : ICrmLeadPort, IInjectScoped
{
    private const string Campos = "Id, Name, Company, Email, Phone, Status, LeadSource, CreatedDate";

    public async Task<IReadOnlyList<LeadDto>> ListarAsync(
        string? nome, string? status, int pular, int quantidade, CancellationToken cancellationToken)
    {
        var filtros = new List<string>();
        if (!string.IsNullOrWhiteSpace(nome))
            filtros.Add($"Name LIKE {SoqlHelper.ComecaCom(nome)}");
        if (!string.IsNullOrWhiteSpace(status))
            filtros.Add($"Status = {SoqlHelper.Texto(status)}");

        var onde = filtros.Count == 0 ? string.Empty : $" WHERE {string.Join(" AND ", filtros)}";
        var soql = $"SELECT {Campos} FROM Lead{onde} ORDER BY Name, Id LIMIT {quantidade} OFFSET {pular}";

        var registros = await cliente.ConsultarAsync<LeadRegistro>(soql, cancellationToken);
        return registros.Select(LeadMapper.ParaDto).ToList();
    }

    public async Task<LeadDto?> ObterAsync(string idCrm, CancellationToken cancellationToken)
    {
        var soql = $"SELECT {Campos} FROM Lead WHERE Id = {SoqlHelper.Texto(idCrm)}";

        var registros = await cliente.ConsultarAsync<LeadRegistro>(soql, cancellationToken);
        return registros.Select(LeadMapper.ParaDto).FirstOrDefault();
    }
}
