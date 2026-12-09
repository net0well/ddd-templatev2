using IntegrationHub.IntegrationTests;
using Npgsql;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;

[assembly: AssemblyFixture(typeof(Infraestrutura))]

namespace IntegrationHub.IntegrationTests;

// Sobe PostgreSQL e RabbitMQ uma vez para todos os testes, com as mesmas imagens do AppHost.
public sealed class Infraestrutura : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18.6").Build();
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4.4-management").Build();
    private int _bancosCriados;

    public string ConnectionStringDoPostgres => _postgres.GetConnectionString();

    public string ConnectionStringDoRabbitMq => _rabbitMq.GetConnectionString();

    public async ValueTask InitializeAsync() =>
        await Task.WhenAll(_postgres.StartAsync(), _rabbitMq.StartAsync());

    public async ValueTask DisposeAsync()
    {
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

        return new NpgsqlConnectionStringBuilder(ConnectionStringDoPostgres) { Database = nome }.ConnectionString;
    }
}
