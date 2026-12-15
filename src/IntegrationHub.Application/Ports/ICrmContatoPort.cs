using IntegrationHub.Application.TransferObjects.Common;
using IntegrationHub.Application.TransferObjects.Contatos;

namespace IntegrationHub.Application.Ports;

public interface ICrmContatoPort
{
    // Uma chamada só, com os campos preenchidos, sem ler o contato antes.
    Task<ResultadoAtualizacaoRegistroDto> AtualizarAsync(string idCrm, CamposContatoDto campos, CancellationToken cancellationToken);
}
