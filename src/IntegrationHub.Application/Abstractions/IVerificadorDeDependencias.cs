using IntegrationHub.Application.TransferObjects.Status;

namespace IntegrationHub.Application.Abstractions;

public interface IVerificadorDeDependencias
{
    Task<IReadOnlyList<DependenciaDto>> VerificarAsync(CancellationToken cancellationToken);
}
