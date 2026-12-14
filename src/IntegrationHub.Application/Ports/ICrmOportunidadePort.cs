using IntegrationHub.Application.TransferObjects.Common;
using IntegrationHub.Application.TransferObjects.Oportunidades;

namespace IntegrationHub.Application.Ports;

public interface ICrmOportunidadePort
{
    // Uma chamada só, com os campos preenchidos, sem ler a oportunidade antes.
    Task<ResultadoAtualizacaoRegistroDto> AtualizarAsync(string idCrm, CamposOportunidadeDto campos, CancellationToken cancellationToken);
}
