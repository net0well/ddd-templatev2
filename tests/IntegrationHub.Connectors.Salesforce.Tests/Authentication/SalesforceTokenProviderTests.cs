using System.Diagnostics.Metrics;
using IntegrationHub.Application.Common.Metrics;
using IntegrationHub.Connectors.Salesforce.Authentication;
using IntegrationHub.Connectors.Salesforce.Options;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Internal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace IntegrationHub.Connectors.Salesforce.Tests.Authentication;

public sealed class SalesforceTokenProviderTests
{
    private const string Token = "token-de-teste";

    private static readonly Dictionary<string, string> PedidoEsperado = new()
    {
        ["grant_type"] = "client_credentials",
        ["client_id"] = SalesforceFalso.ClientId,
        ["client_secret"] = SalesforceFalso.ClientSecret
    };

    // A barra no fim do domínio não muda o caminho do pedido.
    [Fact]
    public async Task DevePedirPorClientCredentialsNoDominioEGuardar_QuandoOCacheEstiverVazio()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken(Token);
        using var host = salesforce.CriarHost(urlDoDominio: salesforce.Url + "/");
        var tokens = host.Services.GetRequiredService<ISalesforceTokenProvider>();

        var primeiro = await tokens.ObterAsync(TestContext.Current.CancellationToken);
        var pedidosDepoisDoPrimeiro = salesforce.ChamadasAoToken();
        var seguinte = await tokens.ObterAsync(TestContext.Current.CancellationToken);

        primeiro.ShouldBe(Token);
        pedidosDepoisDoPrimeiro.ShouldHaveSingleItem().ShouldBe(PedidoEsperado, ignoreOrder: true);
        seguinte.ShouldBe(Token);
        salesforce.ChamadasAoToken().Count.ShouldBe(1);
        salesforce.Servidor.LogEntries.ShouldHaveSingleItem().RequestMessage!.Method.ShouldBe("POST");
    }

    [Fact]
    public async Task DevePedirUmTokenSo_QuandoObterTresVezesSeguidas()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken(Token);
        using var host = salesforce.CriarHost();
        var tokens = host.Services.GetRequiredService<ISalesforceTokenProvider>();

        var primeiro = await tokens.ObterAsync(TestContext.Current.CancellationToken);
        var segundo = await tokens.ObterAsync(TestContext.Current.CancellationToken);
        var terceiro = await tokens.ObterAsync(TestContext.Current.CancellationToken);

        new[] { primeiro, segundo, terceiro }.ShouldAllBe(token => token == Token);
        salesforce.ChamadasAoToken().ShouldHaveSingleItem().ShouldBe(PedidoEsperado, ignoreOrder: true);
    }

    [Fact]
    public async Task DevePedirUmTokenSo_QuandoDezChamadasSimultaneasEncontraremOCacheVazio()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken(Token, espera: TimeSpan.FromMilliseconds(300));
        using var host = salesforce.CriarHost();
        var tokens = host.Services.GetRequiredService<ISalesforceTokenProvider>();

        var obtidos = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => tokens.ObterAsync(TestContext.Current.CancellationToken).AsTask()));

        obtidos.Length.ShouldBe(10);
        obtidos.ShouldAllBe(token => token == Token);
        salesforce.ChamadasAoToken().ShouldHaveSingleItem().ShouldBe(PedidoEsperado, ignoreOrder: true);
    }

    // Com a duração padrão (50 min) e com uma configurada (20 min): nenhum pedido novo 1 s antes do fim, um pedido novo
    // 1 s depois.
    [Fact]
    public async Task DevePedirOutroTokenSoDepoisDaDuracaoDoToken_QuandoOTokenEstiverGuardado()
    {
        var padrao = await PedidosAoRedorDoFimAsync(duracaoConfigurada: null, fim: TimeSpan.FromMinutes(50));
        var vinteMinutos = await PedidosAoRedorDoFimAsync(TimeSpan.FromMinutes(20), TimeSpan.FromMinutes(20));

        padrao.ShouldBe((AntesDoFim: 1, DepoisDoFim: 2));
        vinteMinutos.ShouldBe((AntesDoFim: 1, DepoisDoFim: 2));
    }

    [Fact]
    public async Task DeveSomarUmNaMetricaDeTokens_QuandoPedirUmToken()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken(Token);
        using var host = salesforce.CriarHost();
        using var coletor = new MetricCollector<long>(
            host.Services.GetRequiredService<IMeterFactory>(), IntegrationHubMetrics.Nome, "integrationhub.salesforce.tokens");
        var tokens = host.Services.GetRequiredService<ISalesforceTokenProvider>();

        await tokens.ObterAsync(TestContext.Current.CancellationToken);
        await tokens.ObterAsync(TestContext.Current.CancellationToken);
        var depoisDoPrimeiroPedido = coletor.GetMeasurementSnapshot().Select(medida => medida.Value).ToList();
        await tokens.DescartarAsync(TestContext.Current.CancellationToken);
        await tokens.ObterAsync(TestContext.Current.CancellationToken);

        depoisDoPrimeiroPedido.ShouldBe([1L]);
        coletor.GetMeasurementSnapshot().Select(medida => medida.Value).ShouldBe([1L, 1L]);
        salesforce.ChamadasAoToken().Count.ShouldBe(2);
    }

    // Com um cache distribuído registrado, o HybridCache só lê nele a própria marca de invalidação por tag: o token nunca
    // é gravado nem lido lá.
    [Fact]
    public async Task DeveNuncaUsarOCacheDistribuido_QuandoGuardarOToken()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken(Token);
        var cacheDistribuido = new CacheDistribuidoFalso();
        using var host = salesforce.CriarHost(configurar: servicos => servicos.AddSingleton<IDistributedCache>(cacheDistribuido));
        var tokens = host.Services.GetRequiredService<ISalesforceTokenProvider>();

        var primeiro = await tokens.ObterAsync(TestContext.Current.CancellationToken);
        var seguinte = await tokens.ObterAsync(TestContext.Current.CancellationToken);

        new[] { primeiro, seguinte }.ShouldAllBe(token => token == Token);
        salesforce.ChamadasAoToken().Count.ShouldBe(1);
        cacheDistribuido.Chamadas.ShouldAllBe(chamada => chamada.StartsWith("Get", StringComparison.Ordinal));
        cacheDistribuido.Chamadas.ShouldAllBe(chamada => !chamada.EndsWith(" salesforce:token", StringComparison.Ordinal));
    }

    [Fact]
    public async Task DeveRegistrarInformationSemOToken_QuandoObterUmToken()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken(Token);
        var logs = new ColetorLogs();
        using var host = salesforce.CriarHost(logs);
        var tokens = host.Services.GetRequiredService<ISalesforceTokenProvider>();

        await tokens.ObterAsync(TestContext.Current.CancellationToken);

        logs.Da<SalesforceTokenProvider>().ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            registro => registro.Nivel.ShouldBe(LogLevel.Information),
            registro => registro.Texto.ShouldStartWith("Token do Salesforce obtido."));
        logs.Registros.ShouldAllBe(registro => !registro.Texto.Contains(Token) && !registro.Texto.Contains(SalesforceFalso.ClientSecret));
    }

    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    public async Task DeveRecusarSemOCorpoNemOSegredo_QuandoOSalesforceRecusarACredencial(int status)
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoTokenComStatus(status, new { error = "invalid_client", error_description = "invalid client credentials" });
        using var host = salesforce.CriarHost();
        var tokens = host.Services.GetRequiredService<ISalesforceTokenProvider>();

        var falha = await Should.ThrowAsync<InvalidOperationException>(() => tokens.ObterAsync(TestContext.Current.CancellationToken).AsTask());

        falha.Message.ShouldBe($"O Salesforce recusou a credencial do conector (status {status}).");
        falha.ToString().ShouldNotContain("invalid_client");
        falha.ToString().ShouldNotContain("invalid client credentials");
        falha.ToString().ShouldNotContain(SalesforceFalso.ClientSecret);
    }

    // O erro de servidor sobe como falha HTTP, que o conector traduz em indisponibilidade.
    [Fact]
    public async Task DeveLancarFalhaHttp_QuandoOPedidoDeTokenDerErroDeServidor()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoTokenComStatus(500, new { error = "server_error" });
        using var host = salesforce.CriarHost();
        var tokens = host.Services.GetRequiredService<ISalesforceTokenProvider>();

        var falha = await Should.ThrowAsync<HttpRequestException>(() => tokens.ObterAsync(TestContext.Current.CancellationToken).AsTask());

        falha.StatusCode.ShouldBe(System.Net.HttpStatusCode.InternalServerError);
    }

    [Fact]
    public async Task DeveRecusar_QuandoARespostaNaoTrouxerOToken()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoTokenComStatus(200, new { token_type = "Bearer", scope = "api" });
        using var host = salesforce.CriarHost();
        var tokens = host.Services.GetRequiredService<ISalesforceTokenProvider>();

        var falha = await Should.ThrowAsync<InvalidOperationException>(() => tokens.ObterAsync(TestContext.Current.CancellationToken).AsTask());

        falha.Message.ShouldBe("O Salesforce não devolveu o token de acesso.");
    }

    // Pede o token, avança o relógio até 1 s antes do fim e pede de novo, avança até 1 s depois do fim e pede outra vez.
    // Devolve quantos pedidos de token o Salesforce tinha recebido antes e depois do fim.
    private static async Task<(int AntesDoFim, int DepoisDoFim)> PedidosAoRedorDoFimAsync(TimeSpan? duracaoConfigurada, TimeSpan fim)
    {
        var relogio = new FakeTimeProvider(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero));
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken(Token);
        using var host = salesforce.CriarHost(configurar: servicos =>
        {
            // O HybridCache guarda o token no MemoryCache, que mede a validade pelo relógio das MemoryCacheOptions, e não
            // pelo TimeProvider: o teste avança esse relógio em vez de esperar.
            servicos.Configure<MemoryCacheOptions>(opcoes => opcoes.Clock = new RelogioMemoryCache(relogio));
            if (duracaoConfigurada is not null)
                servicos.Configure<SalesforceOptions>(opcoes => opcoes.DuracaoDoToken = duracaoConfigurada.Value);
        });
        var tokens = host.Services.GetRequiredService<ISalesforceTokenProvider>();

        await tokens.ObterAsync(TestContext.Current.CancellationToken);
        relogio.Advance(fim - TimeSpan.FromSeconds(1));
        await tokens.ObterAsync(TestContext.Current.CancellationToken);
        var antesDoFim = salesforce.ChamadasAoToken().Count;
        relogio.Advance(TimeSpan.FromSeconds(2));
        await tokens.ObterAsync(TestContext.Current.CancellationToken);

        return (antesDoFim, salesforce.ChamadasAoToken().Count);
    }

    private sealed class RelogioMemoryCache(TimeProvider relogio) : ISystemClock
    {
        public DateTimeOffset UtcNow => relogio.GetUtcNow();
    }
}
