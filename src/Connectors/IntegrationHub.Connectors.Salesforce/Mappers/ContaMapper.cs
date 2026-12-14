using IntegrationHub.Application.TransferObjects.Contas;
using IntegrationHub.Connectors.Salesforce.ExternalModels;

namespace IntegrationHub.Connectors.Salesforce.Mappers;

public static class ContaMapper
{
    public static AccountCampos ParaSalesforce(CamposContaDto campos) =>
        new(campos.Nome, campos.Telefone, campos.Site, campos.Setor);
}
