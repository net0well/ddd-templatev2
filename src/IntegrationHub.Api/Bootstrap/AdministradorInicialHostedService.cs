using IntegrationHub.Application.Commands.Usuarios.GarantirAdministradorInicial;
using IntegrationHub.Application.Common.Exceptions;
using Polly;
using Polly.Retry;
using Wolverine;

namespace IntegrationHub.Api.Bootstrap;

// Garante o administrador inicial logo depois da subida. Com o Keycloak fora, tenta de novo com espera crescente; a falha
// fica só no aviso, e a Api continua no ar (exceção que escapa de um BackgroundService derruba o host).
public sealed class AdministradorInicialHostedService(
    IServiceScopeFactory escopos,
    IHostApplicationLifetime ciclo,
    TimeProvider relogio,
    ILogger<AdministradorInicialHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var tentativas = new ResiliencePipelineBuilder { TimeProvider = relogio }
            .AddRetry(new RetryStrategyOptions
            {
                ShouldHandle = new PredicateBuilder().Handle<ServiceUnavailableException>(),
                MaxRetryAttempts = 4,
                BackoffType = DelayBackoffType.Exponential,
                Delay = TimeSpan.FromSeconds(2)
            })
            .Build();

        try
        {
            await EsperarASubidaAsync(stoppingToken);
            await tentativas.ExecuteAsync(GarantirAsync, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // A Api está parando: a subida seguinte tenta de novo.
        }
        catch (Exception excecao)
        {
            // Só o tipo: a mensagem de quem falhou pode trazer dado pessoal.
            logger.LogWarning("O administrador inicial não foi garantido na subida ({TipoErro}); a subida seguinte tenta de novo.",
                excecao.GetType().Name);
        }
    }

    // Com a aplicação no ar, o Wolverine já subiu, qualquer que seja a ordem dos hosted services.
    private async Task EsperarASubidaAsync(CancellationToken stoppingToken)
    {
        var subiu = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using (ciclo.ApplicationStarted.Register(() => subiu.TrySetResult()))
            await subiu.Task.WaitAsync(stoppingToken);
    }

    private async ValueTask GarantirAsync(CancellationToken cancellationToken)
    {
        await using var escopo = escopos.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>()
            .InvokeAsync(new GarantirAdministradorInicialRequest(), cancellationToken);
    }
}
