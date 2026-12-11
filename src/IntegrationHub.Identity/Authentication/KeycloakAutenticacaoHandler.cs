using System.Net;
using System.Net.Http.Headers;

namespace IntegrationHub.Identity.Authentication;

public sealed class KeycloakAutenticacaoHandler(IKeycloakTokenProvider tokens) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var resposta = await EnviarComTokenAsync(request, cancellationToken);
        if (resposta.StatusCode != HttpStatusCode.Unauthorized)
            return resposta;

        // Token recusado antes do previsto: descarta o do cache e repete uma vez com um novo.
        resposta.Dispose();
        await tokens.DescartarAsync(cancellationToken);
        return await EnviarComTokenAsync(request, cancellationToken);
    }

    private async Task<HttpResponseMessage> EnviarComTokenAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokens.ObterAsync(cancellationToken));
        return await base.SendAsync(request, cancellationToken);
    }
}
