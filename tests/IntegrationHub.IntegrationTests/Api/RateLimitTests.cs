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
        // Mesmo nome e sub diferente: a partição tem de ser pelo sub, não pelo nome.
        var primeiro = TokenDeTeste.Gerar("usuario-1", [], nome: "mesmo.nome");
        var segundo = TokenDeTeste.Gerar("usuario-2", [], nome: "mesmo.nome");

        var doPrimeiro = new List<int>();
        for (var chamada = 0; chamada < 3; chamada++)
            doPrimeiro.Add(await StatusAsync(host, "/teste/sem-politica", primeiro));
        var doSegundo = await StatusAsync(host, "/teste/sem-politica", segundo);

        doPrimeiro.ShouldBe([204, 204, 429]);
        doSegundo.ShouldBe(204);
    }

    [Fact]
    public async Task DeveUsarOsLimitesDaConfiguracao_QuandoMontarAsPoliticas()
    {
        await using var host = await IniciarAsync(limitePorUsuario: 5, limiteSalesforce: 2, periodo: "00:00:01");

        var salesforce = await SequenciaAsync(host, "/teste/salesforce", "usuario-1", 3);
        var porUsuario = await SequenciaAsync(host, "/teste/sem-politica", "usuario-2", 6);
        // A janela e o período de reposição também vêm da configuração: passado 1 s, os dois voltam a atender.
        await Task.Delay(TimeSpan.FromSeconds(2.5), TestContext.Current.CancellationToken);
        var salesforceDepois = await SequenciaAsync(host, "/teste/salesforce", "usuario-1", 1);
        var porUsuarioDepois = await SequenciaAsync(host, "/teste/sem-politica", "usuario-2", 1);

        salesforce.ShouldBe([204, 204, 429]);
        porUsuario.ShouldBe([204, 204, 204, 204, 204, 429]);
        salesforceDepois.ShouldBe([204]);
        porUsuarioDepois.ShouldBe([204]);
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

    // Por padrão, sem reposição durante o teste: o limite só volta depois de uma hora.
    private Task<IAlbaHost> IniciarAsync(int limitePorUsuario, int limiteSalesforce, string periodo = "01:00:00") =>
        AppDeTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseSetting("Seguranca:RateLimit:PorUsuario:Limite", limitePorUsuario.ToString());
            builder.UseSetting("Seguranca:RateLimit:PorUsuario:Reposicao", "1");
            builder.UseSetting("Seguranca:RateLimit:PorUsuario:PeriodoReposicao", periodo);
            builder.UseSetting("Seguranca:RateLimit:Salesforce:Limite", limiteSalesforce.ToString());
            builder.UseSetting("Seguranca:RateLimit:Salesforce:Janela", periodo);
        });

    private static async Task<int> StatusAsync(IAlbaHost host, string url, string token)
    {
        var resultado = await host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            cenario.WithBearerToken(token);
            cenario.IgnoreStatusCode();
        });

        return resultado.Context.Response.StatusCode;
    }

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
