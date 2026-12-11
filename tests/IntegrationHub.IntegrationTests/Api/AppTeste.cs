using Alba;
using IntegrationHub.IntegrationTests;
using IntegrationHub.IntegrationTests.Api;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Wolverine.Attributes;

// Põe os handlers e validators só de teste na descoberta do Wolverine dos hosts de teste.
[assembly: WolverineModule]

namespace IntegrationHub.IntegrationTests.Api;

// Api completa pelo Alba, com os controllers só de teste de Api/Exemplos.
public sealed class AppTeste(Infraestrutura infraestrutura) : IAsyncLifetime
{
    private IAlbaHost? _host;

    public IAlbaHost Host => _host ?? throw new InvalidOperationException("A Api de teste ainda não subiu.");

    public async ValueTask InitializeAsync() => _host = await IniciarAsync(infraestrutura);

    public async ValueTask DisposeAsync()
    {
        if (_host is not null)
            await _host.DisposeAsync();
    }

    // Cada host ganha um banco vazio: o Wolverine cria o schema dele na subida, e hosts em paralelo no mesmo banco colidiriam.
    public static async Task<IAlbaHost> IniciarAsync(Infraestrutura infraestrutura, Action<IWebHostBuilder>? configurar = null)
    {
        var banco = await infraestrutura.CriarBancoAsync(TestContext.Current.CancellationToken);

        return await AlbaHost.For<Program>(builder =>
        {
            builder.UseSetting("ConnectionStrings:integrationhub-db", banco);
            builder.UseSetting("ConnectionStrings:rabbitmq", infraestrutura.ConnectionStringDoRabbitMq);
            builder.UseSetting("Autenticacao:Authority", infraestrutura.AuthorityDoKeycloak);
            builder.UseSetting("Autenticacao:Audience", TokenTeste.Audience);
            builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", infraestrutura.EnderecoDoColetorDeTelemetria);
            builder.UseSetting("OTEL_EXPORTER_OTLP_PROTOCOL", "http/protobuf");
            builder.ConfigureTestServices(services =>
            {
                services.AddControllers().AddApplicationPart(typeof(AppTeste).Assembly);

                // O Keycloak falso responde em HTTP também nos hosts de Staging e Production.
                services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opcoes => opcoes.RequireHttpsMetadata = false);

                // Valida os tokens de teste pela chave local, sem buscar a configuração no Keycloak.
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opcoes =>
                {
                    opcoes.ConfigurationManager = null;
                    opcoes.TokenValidationParameters.ValidIssuer = TokenTeste.Emissor;
                    opcoes.TokenValidationParameters.IssuerSigningKey = TokenTeste.Chave;
                });
            });
            configurar?.Invoke(builder);
        });
    }
}
