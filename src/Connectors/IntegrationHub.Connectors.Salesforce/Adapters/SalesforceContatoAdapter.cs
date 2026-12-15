using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Common;
using IntegrationHub.Application.TransferObjects.Contatos;
using IntegrationHub.Connectors.Salesforce.Http;
using IntegrationHub.Connectors.Salesforce.Mappers;

namespace IntegrationHub.Connectors.Salesforce.Adapters;

public sealed class SalesforceContatoAdapter(SalesforceClient cliente) : ICrmContatoPort, IInjectScoped
{
    public Task<ResultadoAtualizacaoRegistroDto> AtualizarAsync(string idCrm, CamposContatoDto campos, CancellationToken cancellationToken) =>
        cliente.AtualizarAsync("Contact", idCrm, ContatoMapper.ParaSalesforce(campos), cancellationToken);
}
