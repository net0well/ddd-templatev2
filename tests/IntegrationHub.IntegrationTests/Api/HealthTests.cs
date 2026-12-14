using Alba;
using IntegrationHub.Api.HealthChecks;
using IntegrationHub.IntegrationTests.Api.Salesforce;
using IntegrationHub.Persistence.Context;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class HealthTests(AppTeste app, Infraestrutura infraestrutura) : IClassFixture<AppTeste>
{
    private const string SenhaErrada = "senha-errada-que-nao-pode-vazar";

    [Fact]
    public async Task DeveResponderHealthySemChecar_QuandoChamarAlive()
    {
        await using var host = await IniciarComDependenciasForaAsync(Dependencias.PostgreSql, Dependencias.RabbitMq, Dependencias.Keycloak);

        var alive = await ChamarAsync(host, "/alive");
        var health = await ChamarAsync(host, "/health");

        alive.ShouldBe((200, "Healthy"));
        health.ShouldBe((503, "Unhealthy"));
    }

    [Fact]
    public async Task DeveResponderHealthy_QuandoAsDependenciasResponderem()
    {
        var health = await ChamarAsync(app.Host, "/health");

        health.ShouldBe((200, "Healthy"));
    }

    [Fact]
    public async Task DeveResponder503SemDetalhe_QuandoUmaDependenciaFalhar()
    {
        var respostas = new List<(string Fora, int Status, string Corpo)>();
        foreach (var fora in new[] { Dependencias.PostgreSql, Dependencias.RabbitMq, Dependencias.Keycloak })
        {
            await using var host = await IniciarComDependenciasForaAsync(fora);
            var (status, corpo) = await ChamarAsync(host, "/health");
            respostas.Add((fora, status, corpo));
        }

        // O corpo é só a situação geral: sem nome da dependência, mensagem de erro ou connection string.
        respostas.ShouldBe(
        [
            (Dependencias.PostgreSql, 503, "Unhealthy"),
            (Dependencias.RabbitMq, 503, "Unhealthy"),
            (Dependencias.Keycloak, 503, "Unhealthy")
        ]);
    }

    // O Salesforce não é dependência de saúde: nem o /health nem o status gastam cota da API (nem pedem o token).
    [Fact]
    public async Task DeveNaoChamarOSalesforce_QuandoChamarHealthEStatus()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var health = await ChamarAsync(host, "/health");
        var status = await host.Scenario(cenario =>
        {
            cenario.Get.Url("/api/v1/status");
            cenario.WithBearerToken(TokenTeste.Gerar("admin.teste", ["hub.analista"]));
        });

        health.ShouldBe((200, "Healthy"));
        status.Context.Response.StatusCode.ShouldBe(200);
        salesforce.Chamadas().ShouldBeEmpty();
    }

    // PostgreSQL e RabbitMQ recusam a senha; o Keycloak falso não conhece o realm. A Api só sobe com o banco no ar (o
    // Wolverine guarda as mensagens nele), então a senha errada vai só para a conexão do DbContext, que o health check usa.
    private Task<IAlbaHost> IniciarComDependenciasForaAsync(params string[] fora) =>
        AppTeste.IniciarAsync(infraestrutura, builder =>
        {
            if (fora.Contains(Dependencias.PostgreSql))
                builder.ConfigureTestServices(services => services.ConfigureDbContext<IntegrationHubDbContext>(opcoes =>
                    opcoes.UseNpgsql(new NpgsqlConnectionStringBuilder(infraestrutura.ConnectionStringDoPostgres) { Password = SenhaErrada }.ConnectionString)));
            if (fora.Contains(Dependencias.RabbitMq))
                builder.UseSetting("ConnectionStrings:rabbitmq",
                    new UriBuilder(infraestrutura.ConnectionStringDoRabbitMq) { Password = SenhaErrada }.Uri.ToString());
            if (fora.Contains(Dependencias.Keycloak))
                builder.UseSetting("Autenticacao:Authority", $"{infraestrutura.AuthorityDoKeycloak}-inexistente");
        });

    private static async Task<(int Status, string Corpo)> ChamarAsync(IAlbaHost host, string url)
    {
        var resultado = await host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            cenario.IgnoreStatusCode();
        });

        return (resultado.Context.Response.StatusCode, await resultado.ReadAsTextAsync());
    }
}
