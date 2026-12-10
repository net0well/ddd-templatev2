using System.Net.Http;
using Yarp.ReverseProxy.Forwarder;

namespace IntegrationHub.Bff.Tests.Swagger;

// Repasse que aceita o certificado autoassinado da Api falsa em https; fora do Development a Api tem de ser https.
public sealed class ForwarderHttpClientFactoryTeste : ForwarderHttpClientFactory
{
    protected override void ConfigureHandler(ForwarderHttpClientContext context, SocketsHttpHandler handler)
    {
        base.ConfigureHandler(context, handler);
        handler.SslOptions.RemoteCertificateValidationCallback = (_, _, _, _) => true;
    }
}
