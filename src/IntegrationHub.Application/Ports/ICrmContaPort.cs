using IntegrationHub.Application.TransferObjects.Common;
using IntegrationHub.Application.TransferObjects.Contas;

namespace IntegrationHub.Application.Ports;

public interface ICrmContaPort
{
    // Uma chamada só, com os campos preenchidos, sem ler a conta antes.
    Task<ResultadoAtualizacaoRegistroDto> AtualizarAsync(string idCrm, CamposContaDto campos, CancellationToken cancellationToken);
}
