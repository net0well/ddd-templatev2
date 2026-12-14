using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging;

namespace IntegrationHub.Connectors.Salesforce.Authentication;

public sealed class SalesforceAutenticacaoHandler(ISalesforceTokenProvider tokens, ILogger<SalesforceAutenticacaoHandler> logger) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var resposta = await EnviarComTokenAsync(request, cancellationToken);
        if (resposta.StatusCode != HttpStatusCode.Unauthorized)
            return resposta;

        // Token recusado antes do previsto (sessão encerrada ou ociosa): descarta o do cache e repete uma vez com um novo.
        resposta.Dispose();
        logger.LogWarning("O Salesforce recusou o token (401); o conector pede outro e repete a chamada.");
        await tokens.DescartarAsync(cancellationToken);
        var copia = await CopiarAsync(request, cancellationToken);

        return await EnviarComTokenAsync(copia, cancellationToken);
    }

    private async Task<HttpResponseMessage> EnviarComTokenAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokens.ObterAsync(cancellationToken));
        return await base.SendAsync(request, cancellationToken);
    }

    // A repetição sai numa requisição nova, com os mesmos cabeçalhos, opções e corpo da primeira.
    private static async Task<HttpRequestMessage> CopiarAsync(HttpRequestMessage original, CancellationToken cancellationToken)
    {
        var copia = new HttpRequestMessage(original.Method, original.RequestUri)
        {
            Version = original.Version,
            VersionPolicy = original.VersionPolicy
        };
        foreach (var cabecalho in original.Headers)
            copia.Headers.TryAddWithoutValidation(cabecalho.Key, cabecalho.Value);
        foreach (var opcao in original.Options)
            copia.Options.Set(new HttpRequestOptionsKey<object?>(opcao.Key), opcao.Value);

        if (original.Content is not null)
        {
            copia.Content = new ByteArrayContent(await original.Content.ReadAsByteArrayAsync(cancellationToken));
            foreach (var cabecalho in original.Content.Headers)
                copia.Content.Headers.TryAddWithoutValidation(cabecalho.Key, cabecalho.Value);
        }

        return copia;
    }
}
