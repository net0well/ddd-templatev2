using IntegrationHub.Application.TransferObjects.Leads;
using IntegrationHub.Connectors.Salesforce.ExternalModels;
using IntegrationHub.Connectors.Salesforce.Helpers;

namespace IntegrationHub.Connectors.Salesforce.Mappers;

public static class LeadMapper
{
    public static LeadDto ParaDto(LeadRegistro registro) =>
        new(
            registro.Id,
            Vazio(registro.Name),
            Vazio(registro.Company),
            Vazio(registro.Email),
            Vazio(registro.Phone),
            Vazio(registro.Status),
            Vazio(registro.LeadSource),
            DataHoraHelper.Converter(registro.CreatedDate)
                ?? throw new InvalidOperationException("O Salesforce devolveu um lead sem a data de criação."));

    // Campo vazio no Salesforce sai como null.
    private static string? Vazio(string? valor) => string.IsNullOrEmpty(valor) ? null : valor;
}
