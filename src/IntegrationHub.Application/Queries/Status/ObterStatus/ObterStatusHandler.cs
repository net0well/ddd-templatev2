using IntegrationHub.Application.Abstractions;
using IntegrationHub.Application.TransferObjects.Status;

namespace IntegrationHub.Application.Queries.Status.ObterStatus;

public sealed class ObterStatusHandler(IInformacoesDaAplicacao aplicacao, IVerificadorDeDependencias dependencias)
{
    public async Task<StatusDto> Handle(ObterStatusRequest request, CancellationToken cancellationToken) =>
        new(
            aplicacao.Aplicacao,
            aplicacao.Ambiente,
            aplicacao.Versao,
            aplicacao.DataDaVersao,
            await dependencias.VerificarAsync(cancellationToken),
            aplicacao.Conectores);
}
