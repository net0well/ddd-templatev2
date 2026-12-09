using Microsoft.Extensions.Diagnostics.HealthChecks;
using RabbitMQ.Client;

namespace IntegrationHub.Api.HealthChecks;

// Abre e fecha uma conexão; falha de conexão vira Unhealthy pelo próprio HealthCheckService.
public sealed class RabbitMqHealthCheck(IConfiguration configuracao) : IHealthCheck
{
    public const string NomeDaConnectionString = "rabbitmq";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (configuracao.GetConnectionString(NomeDaConnectionString) is not { Length: > 0 } connectionString)
            return new HealthCheckResult(context.Registration.FailureStatus);

        var fabrica = new ConnectionFactory { Uri = new Uri(connectionString), AutomaticRecoveryEnabled = false };
        await using var conexao = await fabrica.CreateConnectionAsync(cancellationToken);
        await conexao.CloseAsync(cancellationToken);

        return HealthCheckResult.Healthy();
    }
}
