using IntegrationHub.IntegrationTests;
using IntegrationHub.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

[assembly: AssemblyFixture(typeof(Infraestrutura))]

namespace IntegrationHub.IntegrationTests;

// Sobe PostgreSQL e RabbitMQ uma vez para todos os testes, com as mesmas imagens do AppHost, um Keycloak falso
// que só publica a configuração OpenID do realm (os tokens de teste são validados pela chave local) e um coletor
// OTLP falso, para a Api não esperar um coletor que não existe a cada host que para.
public sealed class Infraestrutura : IAsyncLifetime
{
    private const string CaminhoDoRealm = "/realms/integrationhub";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18.6").Build();
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4.4-management").Build();
    private readonly WireMockServer _keycloak = WireMockServer.Start();
    private readonly WireMockServer _coletorDeTelemetria = WireMockServer.Start();
    private int _bancosCriados;

    public string ConnectionStringDoPostgres => _postgres.GetConnectionString();

    public string ConnectionStringDoRabbitMq => _rabbitMq.GetConnectionString();

    public string AuthorityDoKeycloak => $"{_keycloak.Url}{CaminhoDoRealm}";

    public string EnderecoDoColetorDeTelemetria => _coletorDeTelemetria.Url!;

    public async ValueTask InitializeAsync()
    {
        _keycloak
            .Given(Request.Create().WithPath($"{CaminhoDoRealm}/.well-known/openid-configuration").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(200).WithBodyAsJson(new { issuer = AuthorityDoKeycloak }));
        _coletorDeTelemetria
            .Given(Request.Create().WithPath("/v1/*").UsingPost())
            .RespondWith(Response.Create().WithStatusCode(200));

        await Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());
    }

    public async ValueTask DisposeAsync()
    {
        _keycloak.Dispose();
        _coletorDeTelemetria.Dispose();
        await _postgres.DisposeAsync();
        await _rabbitMq.DisposeAsync();
    }

    // Cada teste que grava ganha um banco vazio, para não depender da ordem dos testes.
    public async Task<string> CriarBancoAsync(CancellationToken cancellationToken)
    {
        var nome = $"teste_{Interlocked.Increment(ref _bancosCriados)}";

        await using (var conexao = new NpgsqlConnection(ConnectionStringDoPostgres))
        {
            await conexao.OpenAsync(cancellationToken);
            await using var comando = new NpgsqlCommand($"CREATE DATABASE {nome}", conexao);
            await comando.ExecuteNonQueryAsync(cancellationToken);
        }

        // O pool de cada banco guardaria as conexões ociosas por 5 minutos depois que o host para; com um banco por host,
        // elas esgotariam o limite de conexões do PostgreSQL. Aqui elas fecham em poucos segundos.
        return new NpgsqlConnectionStringBuilder(ConnectionStringDoPostgres)
        {
            Database = nome,
            ConnectionIdleLifetime = 2,
            ConnectionPruningInterval = 1
        }.ConnectionString;
    }

    // Banco vazio com as migrations do IntegrationHubDbContext aplicadas, como o dotnet ef faz no banco local.
    public async Task<string> CriarBancoComMigrationsAsync(CancellationToken cancellationToken)
    {
        var banco = await CriarBancoAsync(cancellationToken);
        var opcoes = new DbContextOptionsBuilder<IntegrationHubDbContext>();
        IntegrationHubDbContextOptions.Configurar(opcoes, banco);
        await using var contexto = new IntegrationHubDbContext(opcoes.Options);
        await contexto.Database.MigrateAsync(cancellationToken);

        return banco;
    }
}
