using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Casos;
using IntegrationHub.Connectors.Salesforce.ExternalModels;
using IntegrationHub.Connectors.Salesforce.Helpers;
using IntegrationHub.Connectors.Salesforce.Http;
using IntegrationHub.Connectors.Salesforce.Mappers;

namespace IntegrationHub.Connectors.Salesforce.Adapters;

// Campos, filtros e ordem fixos; os valores de quem chama só entram pelo SoqlHelper. A descrição nunca é lida.
public sealed class SalesforceCasoAdapter(SalesforceClient cliente) : ICrmCasoPort, IInjectScoped
{
    private const string Campos = "Id, CaseNumber, Subject, Status, Priority, Origin, AccountId, CreatedDate, ClosedDate";

    public async Task<IReadOnlyList<CasoDto>> ListarAsync(
        string? contaIdCrm, string? status, int pular, int quantidade, CancellationToken cancellationToken)
    {
        var filtros = new List<string>();
        if (!string.IsNullOrWhiteSpace(contaIdCrm))
            filtros.Add($"AccountId = {SoqlHelper.Texto(contaIdCrm)}");
        if (!string.IsNullOrWhiteSpace(status))
            filtros.Add($"Status = {SoqlHelper.Texto(status)}");

        var onde = filtros.Count == 0 ? string.Empty : $" WHERE {string.Join(" AND ", filtros)}";
        var soql = $"SELECT {Campos} FROM Case{onde} ORDER BY CreatedDate DESC, Id DESC LIMIT {quantidade} OFFSET {pular}";

        var registros = await cliente.ConsultarAsync<CaseRegistro>(soql, cancellationToken);
        return registros.Select(CasoMapper.ParaDto).ToList();
    }

    public async Task<CasoDto?> ObterAsync(string idCrm, CancellationToken cancellationToken)
    {
        var soql = $"SELECT {Campos} FROM Case WHERE Id = {SoqlHelper.Texto(idCrm)}";

        var registros = await cliente.ConsultarAsync<CaseRegistro>(soql, cancellationToken);
        return registros.Select(CasoMapper.ParaDto).FirstOrDefault();
    }
}
