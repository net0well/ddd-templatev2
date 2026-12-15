using System.Net;
using System.Text.Json;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Connectors.Salesforce.ExternalModels;
using Microsoft.Extensions.Logging;
using Polly;

namespace IntegrationHub.Connectors.Salesforce.Http;

// Erro de servidor, limite de uso, conexão recusada, demora e circuito aberto viram indisponibilidade. O cancelamento de
// quem chamou segue igual. Os logs não levam corpo, SOQL nem endereço.
public sealed class SalesforceIndisponivelHandler(ILogger<SalesforceIndisponivelHandler> logger) : DelegatingHandler
{
    public const string Codigo = "comum.salesforce_indisponivel";
    public const string Mensagem = "Não foi possível falar com o Salesforce. Tente de novo em alguns minutos.";

    private const string LimiteUsoApi = "REQUEST_LIMIT_EXCEEDED";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        HttpResponseMessage resposta;
        try
        {
            resposta = await base.SendAsync(request, cancellationToken);
        }
        catch (Exception excecao) when (excecao is HttpRequestException or ExecutionRejectedException)
        {
            logger.LogWarning("O Salesforce não respondeu ao {Metodo} ({Excecao}).", request.Method, excecao.GetType().Name);
            throw new ServiceUnavailableException(Codigo, Mensagem);
        }

        if ((int)resposta.StatusCode >= 500 || resposta.StatusCode == HttpStatusCode.TooManyRequests)
        {
            logger.LogWarning("O Salesforce respondeu {Status} ao {Metodo}.", (int)resposta.StatusCode, request.Method);
            resposta.Dispose();
            throw new ServiceUnavailableException(Codigo, Mensagem);
        }

        if (resposta.StatusCode == HttpStatusCode.Forbidden && await RecusouPorLimiteAsync(resposta, cancellationToken))
        {
            logger.LogWarning("O Salesforce recusou por limite de uso da API (REQUEST_LIMIT_EXCEEDED).");
            resposta.Dispose();
            throw new ServiceUnavailableException(Codigo, Mensagem);
        }

        return resposta;
    }

    // Ler os bytes deixa o corpo em buffer sem fechar o stream da resposta: o 403 que não é de limite volta para o cliente
    // com o corpo ainda legível.
    private static async Task<bool> RecusouPorLimiteAsync(HttpResponseMessage resposta, CancellationToken cancellationToken)
    {
        var corpo = await resposta.Content.ReadAsByteArrayAsync(cancellationToken);
        var erros = JsonSerializer.Deserialize<List<ErroSalesforce>>(corpo, JsonSerializerOptions.Web);

        return erros?.Any(erro => erro.ErrorCode == LimiteUsoApi) == true;
    }
}
