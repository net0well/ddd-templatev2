using Alba;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Bff.Tests;

// BFF completo pelo Alba, sem Docker, com a configuração obrigatória e o build de teste do app no wwwroot; cada teste
// pode trocá-la antes da subida.
public sealed class BffTeste(Infraestrutura infraestrutura) : IAsyncLifetime
{
    private IAlbaHost? _host;

    public IAlbaHost Host => _host ?? throw new InvalidOperationException("O BFF de teste ainda não subiu.");

    public async ValueTask InitializeAsync() => _host = await IniciarAsync(infraestrutura);

    public async ValueTask DisposeAsync()
    {
        if (_host is not null)
            await _host.DisposeAsync();
    }

    public static async Task<IAlbaHost> IniciarAsync(Infraestrutura infraestrutura, Action<IWebHostBuilder>? configurar = null) =>
        await AlbaHost.For<Program>(builder =>
        {
            builder.UseSetting("Autenticacao:Authority", infraestrutura.Keycloak.Authority);
            builder.UseSetting("Autenticacao:ClientId", "integrationhub-web");
            builder.UseSetting("Autenticacao:ClientSecret", "segredo-de-teste");
            builder.UseSetting("Api:UrlBase", "http://api.teste");
            builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", infraestrutura.EnderecoDoColetorDeTelemetria);
            builder.UseSetting("OTEL_EXPORTER_OTLP_PROTOCOL", "http/protobuf");
            builder.UseWebRoot(infraestrutura.PastaBuild);
            configurar?.Invoke(builder);
        });

    // BFF ligado ao Keycloak falso do próprio teste (que decide a resposta do endpoint de token) e ao relógio do teste.
    public static Task<IAlbaHost> IniciarAsync(Infraestrutura infraestrutura, KeycloakFalso keycloak, TimeProvider relogio) =>
        IniciarAsync(infraestrutura, builder =>
        {
            builder.UseSetting("Autenticacao:Authority", keycloak.Authority);
            builder.ConfigureTestServices(servicos => servicos.AddSingleton(relogio));
        });
}
