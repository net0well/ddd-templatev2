using Alba;
using Microsoft.AspNetCore.Hosting;

namespace IntegrationHub.Web.Tests;

// Web completo pelo Alba, sem Docker, com a configuração obrigatória; cada teste pode trocá-la antes da subida.
public sealed class WebDeTeste : IAsyncLifetime
{
    private IAlbaHost? _host;

    public IAlbaHost Host => _host ?? throw new InvalidOperationException("O Web de teste ainda não subiu.");

    public async ValueTask InitializeAsync() => _host = await IniciarAsync();

    public async ValueTask DisposeAsync()
    {
        if (_host is not null)
            await _host.DisposeAsync();
    }

    public static async Task<IAlbaHost> IniciarAsync(Action<IWebHostBuilder>? configurar = null) =>
        await AlbaHost.For<Program>(builder =>
        {
            builder.UseSetting("Autenticacao:Authority", "http://keycloak.teste/realms/integrationhub");
            builder.UseSetting("Autenticacao:ClientId", "integrationhub-web");
            builder.UseSetting("Autenticacao:ClientSecret", "segredo-de-teste");
            builder.UseSetting("Api:UrlBase", "http://api.teste");
            configurar?.Invoke(builder);
        });
}
