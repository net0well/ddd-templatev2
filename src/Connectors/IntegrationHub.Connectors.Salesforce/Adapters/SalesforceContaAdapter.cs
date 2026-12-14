using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Common;
using IntegrationHub.Application.TransferObjects.Contas;
using IntegrationHub.Connectors.Salesforce.Http;
using IntegrationHub.Connectors.Salesforce.Mappers;

namespace IntegrationHub.Connectors.Salesforce.Adapters;

public sealed class SalesforceContaAdapter(SalesforceClient cliente) : ICrmContaPort, IInjectScoped
{
    public Task<ResultadoAtualizacaoRegistroDto> AtualizarAsync(string idCrm, CamposContaDto campos, CancellationToken cancellationToken) =>
        cliente.AtualizarAsync("Account", idCrm, ContaMapper.ParaSalesforce(campos), cancellationToken);
}
