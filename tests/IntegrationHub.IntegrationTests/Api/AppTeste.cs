using Alba;
using IntegrationHub.Api.Bootstrap;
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

    // Cada host ganha um banco próprio: o Wolverine cria o schema dele na subida, e hosts em paralelo no mesmo banco
    // colidiriam. As migrations são aplicadas aqui, antes da subida, porque a Api nunca as aplica. O administrador inicial
    // só roda quando o teste pede: na subida, ele chamaria o Keycloak falso do teste, que conta as chamadas.
    public static async Task<IAlbaHost> IniciarAsync(Infraestrutura infraestrutura, Action<IWebHostBuilder>? configurar = null,
        bool aplicarMigrations = true, bool administradorInicial = false)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var banco = aplicarMigrations
            ? await infraestrutura.CriarBancoComMigrationsAsync(cancellationToken)
            : await infraestrutura.CriarBancoAsync(cancellationToken);

        return await AlbaHost.For<Program>(builder =>
        {
            builder.UseSetting("ConnectionStrings:integrationhub-db", banco);
            builder.UseSetting("ConnectionStrings:rabbitmq", infraestrutura.ConnectionStringDoRabbitMq);
            builder.UseSetting("Autenticacao:Authority", infraestrutura.AuthorityDoKeycloak);
            builder.UseSetting("Autenticacao:Audience", TokenTeste.Audience);
            builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", infraestrutura.EnderecoDoColetorDeTelemetria);
            builder.UseSetting("OTEL_EXPORTER_OTLP_PROTOCOL", "http/protobuf");
            // Endereço https que nenhum teste chama, para o host de Production subir; os testes de usuários apontam
            // para o próprio Keycloak falso (KeycloakFalso.Configurar).
            builder.UseSetting("Identidade:Keycloak:UrlBase", "https://keycloak.teste");
            builder.UseSetting("Identidade:Keycloak:ClientSecret", "segredo-de-teste");
            // O mesmo para o Salesforce: um endereço https que nenhum teste chama.
            builder.UseSetting("Conectores:Salesforce:UrlDoDominio", "https://salesforce.teste");
            builder.UseSetting("Conectores:Salesforce:ClientId", "client-id-de-teste");
            builder.UseSetting("Conectores:Salesforce:ClientSecret", "segredo-de-teste");
            builder.ConfigureTestServices(services =>
            {
                services.AddControllers().AddApplicationPart(typeof(AppTeste).Assembly);
                if (!administradorInicial)
                    services.Remove(services.Single(servico => servico.ImplementationType == typeof(AdministradorInicialHostedService)));

                // O Keycloak falso responde em HTTP também no host de Production.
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
