using IntegrationHub.Api.HealthChecks;
using IntegrationHub.Application.Abstractions;
using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Application.Common.Status;
using IntegrationHub.Application.TransferObjects.Status;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace IntegrationHub.Api.Status;

// Usa os mesmos health checks do /health; a mensagem e a exceção de cada um ficam fora da resposta.
public sealed class VerificadorDeDependencias(HealthCheckService healthChecks) : IVerificadorDeDependencias, IInjectScoped
{
    public async Task<IReadOnlyList<DependenciaDto>> VerificarAsync(CancellationToken cancellationToken)
    {
        var relatorio = await healthChecks.CheckHealthAsync(registro => registro.Tags.Contains(Dependencias.Tag), cancellationToken);

        return relatorio.Entries
            .Select(entrada => new DependenciaDto(
                entrada.Key,
                entrada.Value.Status == HealthStatus.Healthy ? SituacaoDependencia.Conectado : SituacaoDependencia.Erro,
                (long)entrada.Value.Duration.TotalMilliseconds))
            .ToList();
    }
}
