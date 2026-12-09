using System.Text.Json;
using Alba;
using Microsoft.AspNetCore.Hosting;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class RateLimitTests(Infraestrutura infraestrutura)
{
    [Fact]
    public async Task DeveResponder429ComRetryAfter_QuandoPassarDoLimite()
    {
        await using var host = await IniciarAsync(limitePorUsuario: 2, limiteSalesforce: 30);
        await ChamarAsync(host, "/teste/sem-politica", "usuario-1", 204);
        await ChamarAsync(host, "/teste/sem-politica", "usuario-1", 204);

        var recusada = await ChamarAsync(host, "/teste/sem-politica", "usuario-1", 429);

        var problema = await recusada.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("status").GetInt32().ShouldBe(429);
        problema.GetProperty("codigo").GetString().ShouldBe("comum.limite_requisicoes");
        problema.GetProperty("title").GetString().ShouldBe("Limite de requisições excedido");
        int.Parse(recusada.Context.Response.Headers.RetryAfter.ToString()).ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task DeveAtenderOutroUsuario_QuandoUmEstiverLimitado()
    {
        await using var host = await IniciarAsync(limitePorUsuario: 2, limiteSalesforce: 30);
        await ChamarAsync(host, "/teste/sem-politica", "usuario-1", 204);
        await ChamarAsync(host, "/teste/sem-politica", "usuario-1", 204);
        await ChamarAsync(host, "/teste/sem-politica", "usuario-1", 429);

        var outroUsuario = await ChamarAsync(host, "/teste/sem-politica", "usuario-2", 204);

        outroUsuario.Context.Response.StatusCode.ShouldBe(204);
    }

    [Fact]
    public async Task DeveUsarOsLimitesDaConfiguracao_QuandoMontarAsPoliticas()
    {
        await using var host = await IniciarAsync(limitePorUsuario: 5, limiteSalesforce: 2);

        var salesforce = await SequenciaAsync(host, "/teste/salesforce", "usuario-1", 3);
        var porUsuario = await SequenciaAsync(host, "/teste/sem-politica", "usuario-2", 6);

        salesforce.ShouldBe([204, 204, 429]);
        porUsuario.ShouldBe([204, 204, 204, 204, 204, 429]);
    }

    [Fact]
    public async Task DeveIgnorarOLimite_QuandoChamarOsHealthChecks()
    {
        await using var host = await IniciarAsync(limitePorUsuario: 2, limiteSalesforce: 30);

        var alive = await SequenciaAsync(host, "/alive", "usuario-1", 4);
        var health = await SequenciaAsync(host, "/health", "usuario-1", 4);
        var rotaDaApi = await SequenciaAsync(host, "/teste/sem-politica", "usuario-1", 3);

        alive.ShouldBe([200, 200, 200, 200]);
        health.ShouldBe([200, 200, 200, 200]);
        rotaDaApi.ShouldBe([204, 204, 429]);
    }

    // Sem reposição durante o teste: o limite só volta depois de uma hora.
    private Task<IAlbaHost> IniciarAsync(int limitePorUsuario, int limiteSalesforce) =>
        AppDeTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseSetting("Seguranca:RateLimit:PorUsuario:Limite", limitePorUsuario.ToString());
            builder.UseSetting("Seguranca:RateLimit:PorUsuario:Reposicao", "1");
            builder.UseSetting("Seguranca:RateLimit:PorUsuario:PeriodoReposicao", "01:00:00");
            builder.UseSetting("Seguranca:RateLimit:Salesforce:Limite", limiteSalesforce.ToString());
            builder.UseSetting("Seguranca:RateLimit:Salesforce:Janela", "01:00:00");
        });

    private static async Task<List<int>> SequenciaAsync(IAlbaHost host, string url, string usuario, int chamadas)
    {
        var status = new List<int>();
        for (var chamada = 0; chamada < chamadas; chamada++)
        {
            var resultado = await host.Scenario(cenario =>
            {
                cenario.Get.Url(url);
                cenario.WithBearerToken(TokenDeTeste.Gerar(usuario, []));
                cenario.IgnoreStatusCode();
            });
            status.Add(resultado.Context.Response.StatusCode);
        }

        return status;
    }

    private static Task<IScenarioResult> ChamarAsync(IAlbaHost host, string url, string usuario, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            cenario.WithBearerToken(TokenDeTeste.Gerar(usuario, []));
            cenario.StatusCodeShouldBe(status);
        });
}
