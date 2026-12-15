using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Common;
using IntegrationHub.Application.TransferObjects.Oportunidades;
using IntegrationHub.Connectors.Salesforce.Http;
using IntegrationHub.Connectors.Salesforce.Mappers;

namespace IntegrationHub.Connectors.Salesforce.Adapters;

public sealed class SalesforceOportunidadeAdapter(SalesforceClient cliente) : ICrmOportunidadePort, IInjectScoped
{
    public Task<ResultadoAtualizacaoRegistroDto> AtualizarAsync(
        string idCrm, CamposOportunidadeDto campos, CancellationToken cancellationToken) =>
        cliente.AtualizarAsync("Opportunity", idCrm, OportunidadeMapper.ParaSalesforce(campos), cancellationToken);
}
