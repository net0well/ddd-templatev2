using IntegrationHub.Application.TransferObjects.Contatos;
using IntegrationHub.Connectors.Salesforce.ExternalModels;

namespace IntegrationHub.Connectors.Salesforce.Mappers;

public static class ContatoMapper
{
    public static ContactCampos ParaSalesforce(CamposContatoDto campos) =>
        new(campos.Email, campos.Telefone, campos.Cargo);
}
