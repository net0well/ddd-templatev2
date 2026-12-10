using Alba;
using Microsoft.AspNetCore.Hosting;

namespace IntegrationHub.Web.Tests;

// Web completo pelo Alba, sem Docker; cada teste pode trocar a configuração antes da subida.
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
        await AlbaHost.For<Program>(builder => configurar?.Invoke(builder));
}
