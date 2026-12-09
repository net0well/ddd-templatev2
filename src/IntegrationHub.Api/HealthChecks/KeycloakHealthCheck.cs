using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace IntegrationHub.Api.HealthChecks;

// O Keycloak está pronto quando publica a configuração OpenID do realm usado na validação dos tokens.
public sealed class KeycloakHealthCheck(HttpClient httpClient, IConfiguration configuracao) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (configuracao["Autenticacao:Authority"] is not { Length: > 0 } authority)
            return new HealthCheckResult(context.Registration.FailureStatus);

        using var resposta = await httpClient.GetAsync(
            $"{authority.TrimEnd('/')}/.well-known/openid-configuration", HttpCompletionOption.ResponseHeadersRead, cancellationToken);

        return resposta.IsSuccessStatusCode ? HealthCheckResult.Healthy() : new HealthCheckResult(context.Registration.FailureStatus);
    }
}
