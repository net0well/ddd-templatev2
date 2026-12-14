using Alba;
using IntegrationHub.IntegrationTests.Api.Exemplos;
using IntegrationHub.Persistence.Context;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class LogsTests(Infraestrutura infraestrutura)
{
    private const string SenhaDoBanco = "senha-do-banco-que-nao-pode-ir-para-o-log";
    private const string SenhaDoRabbitMq = "senha-do-rabbitmq-que-nao-pode-ir-para-o-log";
    private const string EmailDoUsuario = "maria.silva@exemplo.com";

    [Fact]
    public async Task DeveNaoRegistrarTokenNemConnectionString_QuandoAtenderUmaRequisicao()
    {
        var coletor = new ColetorLogs();
        var token = TokenTeste.Gerar(EmailDoUsuario, ["hub.admin"]);
        var tokenVencido = TokenTeste.Gerar(EmailDoUsuario, ["hub.admin"], validade: TimeSpan.FromMinutes(-10));

        await using (var host = await AppTeste.IniciarAsync(infraestrutura, builder =>
        {
            // Senhas recusadas fazem os health checks falharem e registrarem a exceção: o caso em que mais se vaza. A do
            // banco vai só para a conexão do DbContext, porque a Api não sobe sem o banco do Wolverine.
            builder.ConfigureTestServices(services => services.ConfigureDbContext<IntegrationHubDbContext>(opcoes =>
                opcoes.UseNpgsql(new NpgsqlConnectionStringBuilder(infraestrutura.ConnectionStringDoPostgres) { Password = SenhaDoBanco }.ConnectionString)));
            builder.UseSetting("ConnectionStrings:rabbitmq",
                new UriBuilder(infraestrutura.ConnectionStringDoRabbitMq) { Password = SenhaDoRabbitMq }.Uri.ToString());
            builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore", "Information");
            builder.ConfigureLogging(logging => logging.AddProvider(coletor));
        }))
        {
            await ChamarAsync(host, cenario => cenario.Get.Url("/teste/autenticado"), token, 200);
            await ChamarAsync(host, cenario => cenario.Get.Url("/teste/autenticado"), tokenVencido, 401);
            await ChamarAsync(host, cenario => cenario.Post.Json(new ValidarRegistrosRequest([new(EmailDoUsuario)])).ToUrl("/teste/validacao"), token, 400);
            await ChamarAsync(host, cenario => cenario.Get.Url("/health"), token, 503);
        }

        string[] proibidos = [token, tokenVencido, Assinatura(token), Assinatura(tokenVencido), SenhaDoBanco, SenhaDoRabbitMq, EmailDoUsuario];
        coletor.Registros.ShouldContain(registro => registro.Contains("PostgreSQL") && registro.Contains("Unhealthy"));
        coletor.Registros.Where(registro => proibidos.Any(registro.Contains)).ShouldBeEmpty();
    }

    private static string Assinatura(string token) => token[(token.LastIndexOf('.') + 1)..];

    private static Task<IScenarioResult> ChamarAsync(IAlbaHost host, Action<Scenario> requisicao, string token, int status) =>
        host.Scenario(cenario =>
        {
            requisicao(cenario);
            cenario.WithBearerToken(token);
            cenario.StatusCodeShouldBe(status);
        });
}
