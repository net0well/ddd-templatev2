using System.Text.Json;
using Alba;
using IntegrationHub.IntegrationTests.Api.Usuarios;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class RateLimitTests(Infraestrutura infraestrutura)
{
    [Fact]
    public async Task DeveResponder429ComRetryAfter_QuandoPassarDoLimite()
    {
        await using var host = await IniciarAsync(limitePorUsuario: 2);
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
        await using var host = await IniciarAsync(limitePorUsuario: 2);
        // Mesmo nome e sub diferente: a partição tem de ser pelo sub, não pelo nome.
        var primeiro = TokenTeste.Gerar("usuario-1", [], nome: "mesmo.nome");
        var segundo = TokenTeste.Gerar("usuario-2", [], nome: "mesmo.nome");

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
        await using var host = await IniciarAsync(limitePorUsuario: 5, periodo: "00:00:01");

        var porUsuario = await SequenciaAsync(host, "/teste/sem-politica", "usuario-2", 6);
        // O período de reposição também vem da configuração: passado 1 s, o usuário volta a ser atendido.
        await Task.Delay(TimeSpan.FromSeconds(2.5), TestContext.Current.CancellationToken);
        var porUsuarioDepois = await SequenciaAsync(host, "/teste/sem-politica", "usuario-2", 1);

        porUsuario.ShouldBe([204, 204, 204, 204, 204, 429]);
        porUsuarioDepois.ShouldBe([204]);
    }

    // Janela fixa por sub: o limite volta inteiro quando a janela vira. O limite pequeno vem da configuração do teste.
    [Fact]
    public async Task DeveLimitarATrintaPorMinutoPorUsuario_QuandoUsarAPoliticaSalesforce()
    {
        var doAppsettings = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(PastaDaSolucao(), "src", "IntegrationHub.Api", "appsettings.json"))
            .Build()
            .GetSection("Seguranca:RateLimit:Salesforce");
        await using var host = await IniciarAsync(limitePorUsuario: 100, limiteSalesforce: 2, janelaSalesforce: "00:00:02");
        // Aquece o host antes de medir a janela de 2 s.
        await SequenciaAsync(host, "/teste/sem-politica", "usuario-3", 1);

        var doPrimeiro = await SequenciaAsync(host, "/teste/salesforce", "usuario-1", 2);
        var recusada = await ChamarAsync(host, "/teste/salesforce", "usuario-1", 429);
        var doSegundo = await SequenciaAsync(host, "/teste/salesforce", "usuario-2", 2);
        var foraDaPolitica = await SequenciaAsync(host, "/teste/sem-politica", "usuario-1", 1);
        await Task.Delay(TimeSpan.FromSeconds(2.5), TestContext.Current.CancellationToken);
        var depoisDaJanela = await SequenciaAsync(host, "/teste/salesforce", "usuario-1", 3);

        doAppsettings.GetValue<int>("Limite").ShouldBe(30);
        doAppsettings.GetValue<TimeSpan>("Janela").ShouldBe(TimeSpan.FromMinutes(1));
        doPrimeiro.ShouldBe([204, 204]);
        var problema = await recusada.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("comum.limite_requisicoes");
        int.Parse(recusada.Context.Response.Headers.RetryAfter.ToString()).ShouldBeGreaterThan(0);
        doSegundo.ShouldBe([204, 204]);
        foraDaPolitica.ShouldBe([204]);
        depoisDaJanela.ShouldBe([204, 204, 429]);
    }

    [Fact]
    public async Task DeveContarSoNoPorUsuario_QuandoChamarStatusUsuariosEAuditoria()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.Cadastrar();
        await using var host = await IniciarAsync(limitePorUsuario: 6, limiteSalesforce: 1, configurar: keycloak.Configurar);
        string[] foraDoSalesforce = ["/api/v1/status", "/api/v1/usuarios", "/api/v1/auditoria"];
        var primeiro = TokenTeste.Gerar("usuario-1", ["hub.admin", "hub.analista"]);
        var segundo = TokenTeste.Gerar("usuario-2", ["hub.admin", "hub.analista"]);

        var salesforce = new List<int>();
        for (var chamada = 0; chamada < 2; chamada++)
            salesforce.Add(await StatusAsync(host, "/teste/salesforce", primeiro));
        var comOSalesforceEsgotado = new List<int>();
        foreach (var url in foraDoSalesforce)
            comOSalesforceEsgotado.Add(await StatusAsync(host, url, primeiro));
        // Só o por-usuario conta essas rotas: o sétimo pedido de outro usuário passa do limite dele.
        var doSegundo = new List<int>();
        for (var chamada = 0; chamada < 7; chamada++)
            doSegundo.Add(await StatusAsync(host, foraDoSalesforce[chamada % foraDoSalesforce.Length], segundo));

        salesforce.ShouldBe([204, 429]);
        comOSalesforceEsgotado.ShouldBe([200, 200, 200]);
        doSegundo.ShouldBe([200, 200, 200, 200, 200, 200, 429]);
    }

    [Fact]
    public async Task DeveIgnorarOLimite_QuandoChamarOsHealthChecks()
    {
        await using var host = await IniciarAsync(limitePorUsuario: 2);

        var alive = await SequenciaAsync(host, "/alive", "usuario-1", 4);
        var health = await SequenciaAsync(host, "/health", "usuario-1", 4);
        var rotaDaApi = await SequenciaAsync(host, "/teste/sem-politica", "usuario-1", 3);

        alive.ShouldBe([200, 200, 200, 200]);
        health.ShouldBe([200, 200, 200, 200]);
        rotaDaApi.ShouldBe([204, 204, 429]);
    }

    // Por padrão, sem reposição durante o teste: os limites só voltam depois de uma hora.
    private Task<IAlbaHost> IniciarAsync(int limitePorUsuario, string periodo = "01:00:00", int limiteSalesforce = 30,
        string janelaSalesforce = "01:00:00", Action<IWebHostBuilder>? configurar = null) =>
        AppTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseSetting("Seguranca:RateLimit:PorUsuario:Limite", limitePorUsuario.ToString());
            builder.UseSetting("Seguranca:RateLimit:PorUsuario:Reposicao", "1");
            builder.UseSetting("Seguranca:RateLimit:PorUsuario:PeriodoReposicao", periodo);
            builder.UseSetting("Seguranca:RateLimit:Salesforce:Limite", limiteSalesforce.ToString());
            builder.UseSetting("Seguranca:RateLimit:Salesforce:Janela", janelaSalesforce);
            configurar?.Invoke(builder);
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
                cenario.WithBearerToken(TokenTeste.Gerar(usuario, []));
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
            cenario.WithBearerToken(TokenTeste.Gerar(usuario, []));
            cenario.StatusCodeShouldBe(status);
        });

    private static string PastaDaSolucao()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && !File.Exists(Path.Combine(pasta.FullName, "IntegrationHub.slnx")))
            pasta = pasta.Parent;

        return pasta?.FullName ?? throw new InvalidOperationException("IntegrationHub.slnx não encontrado acima da pasta dos testes.");
    }
}
