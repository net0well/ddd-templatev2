using IntegrationHub.Application.TransferObjects.Casos;
using IntegrationHub.Connectors.Salesforce.ExternalModels;
using IntegrationHub.Connectors.Salesforce.Helpers;

namespace IntegrationHub.Connectors.Salesforce.Mappers;

public static class CasoMapper
{
    // O caso aberto vem sem ClosedDate.
    public static CasoDto ParaDto(CaseRegistro registro) =>
        new(
            registro.Id,
            Vazio(registro.CaseNumber),
            Vazio(registro.Subject),
            Vazio(registro.Status),
            Vazio(registro.Priority),
            Vazio(registro.Origin),
            Vazio(registro.AccountId),
            DataHoraHelper.Converter(registro.CreatedDate)
                ?? throw new InvalidOperationException("O Salesforce devolveu um caso sem a data de criação."),
            DataHoraHelper.Converter(registro.ClosedDate));

    // Campo vazio no Salesforce sai como null.
    private static string? Vazio(string? valor) => string.IsNullOrEmpty(valor) ? null : valor;
}
