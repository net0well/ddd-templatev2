using Alba;
using Microsoft.AspNetCore.Hosting;

namespace IntegrationHub.Web.Tests;

// Web completo pelo Alba, sem Docker, com a configuração obrigatória; cada teste pode trocá-la antes da subida.
public sealed class WebDeTeste(Infraestrutura infraestrutura) : IAsyncLifetime
{
    private IAlbaHost? _host;

    public IAlbaHost Host => _host ?? throw new InvalidOperationException("O Web de teste ainda não subiu.");

    public async ValueTask InitializeAsync() => _host = await IniciarAsync(infraestrutura);

    public async ValueTask DisposeAsync()
    {
        if (_host is not null)
            await _host.DisposeAsync();
    }

    public static async Task<IAlbaHost> IniciarAsync(Infraestrutura infraestrutura, Action<IWebHostBuilder>? configurar = null) =>
        await AlbaHost.For<Program>(builder =>
        {
            builder.UseSetting("Autenticacao:Authority", "http://keycloak.teste/realms/integrationhub");
            builder.UseSetting("Autenticacao:ClientId", "integrationhub-web");
            builder.UseSetting("Autenticacao:ClientSecret", "segredo-de-teste");
            builder.UseSetting("Api:UrlBase", "http://api.teste");
            builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", infraestrutura.EnderecoDoColetorDeTelemetria);
            builder.UseSetting("OTEL_EXPORTER_OTLP_PROTOCOL", "http/protobuf");
            configurar?.Invoke(builder);
        });
}
