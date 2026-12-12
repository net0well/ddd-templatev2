using IntegrationHub.Application.Common.Exceptions;
using Microsoft.Extensions.Logging;
using Polly;

namespace IntegrationHub.Identity.Http;

// Erro de servidor, conexão recusada e demora do Keycloak viram indisponibilidade. O cancelamento de quem chamou segue igual.
public sealed class KeycloakIndisponivelHandler(ILogger<KeycloakIndisponivelHandler> logger) : DelegatingHandler
{
    public const string Codigo = "usuarios.keycloak_indisponivel";
    public const string Mensagem = "Não foi possível falar com o Keycloak. Tente de novo em alguns minutos.";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        HttpResponseMessage resposta;
        try
        {
            resposta = await base.SendAsync(request, cancellationToken);
        }
        catch (Exception excecao) when (excecao is HttpRequestException or ExecutionRejectedException)
        {
            logger.LogWarning(excecao, "O Keycloak não respondeu ao {Metodo}.", request.Method);
            throw new ServiceUnavailableException(Codigo, Mensagem);
        }

        if ((int)resposta.StatusCode < 500)
            return resposta;

        logger.LogWarning("O Keycloak respondeu {Status} ao {Metodo}.", (int)resposta.StatusCode, request.Method);
        resposta.Dispose();
        throw new ServiceUnavailableException(Codigo, Mensagem);
    }
}
