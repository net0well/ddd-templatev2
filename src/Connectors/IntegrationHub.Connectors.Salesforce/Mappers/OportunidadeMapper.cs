using IntegrationHub.Application.TransferObjects.Oportunidades;
using IntegrationHub.Connectors.Salesforce.ExternalModels;

namespace IntegrationHub.Connectors.Salesforce.Mappers;

public static class OportunidadeMapper
{
    public static OpportunityCampos ParaSalesforce(CamposOportunidadeDto campos) =>
        new(campos.Etapa, campos.Valor, campos.DataFechamento);
}
