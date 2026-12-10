using IntegrationHub.Application.TransferObjects.Status;

namespace IntegrationHub.Application.Abstractions;

public interface IDependenciasService
{
    Task<IReadOnlyList<DependenciaDto>> VerificarAsync(CancellationToken cancellationToken);
}
