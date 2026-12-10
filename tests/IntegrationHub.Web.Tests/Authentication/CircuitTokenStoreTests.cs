using Alba;
using IntegrationHub.Web.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace IntegrationHub.Web.Tests.Authentication;

// A sessão chega ao circuito com o access token vencendo em 5 min, como depois da validação do cookie na requisição
// que abre o circuito; o relógio do teste anda depois da primeira leitura.
public sealed class CircuitTokenStoreTests(Infraestrutura infraestrutura)
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DeveRenovarOToken_QuandoOAccessTokenVencer()
    {
        using var keycloak = new KeycloakFalso();
        var relogio = new FakeTimeProvider(Agora);
        await using var host = await WebTeste.IniciarAsync(infraestrutura, keycloak, relogio);
        await using var escopo = host.Services.CreateAsyncScope();
        var tokens = new CircuitTokenStore(AcessoAoHttp(host, escopo), Renovador(host), relogio);
        var cancelamento = TestContext.Current.CancellationToken;

        var doInicio = await tokens.ObterAccessTokenAsync(cancelamento);
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", keycloak.CriarIdToken("admin.teste", SessaoTeste.SoHubAdmin), 300);
        relogio.Advance(TimeSpan.FromSeconds(241));
        var quaseVencido = await tokens.ObterAccessTokenAsync(cancelamento);
        keycloak.ResponderAoToken("access-token-seguinte", "refresh-token-seguinte", keycloak.CriarIdToken("admin.teste", SessaoTeste.SoHubAdmin), 300);
        relogio.Advance(TimeSpan.FromMinutes(6));
        var vencido = await tokens.ObterAccessTokenAsync(cancelamento);

        doInicio.ShouldBe(SessaoTeste.AccessToken);
        quaseVencido.ShouldBe("access-token-novo");
        vencido.ShouldBe("access-token-seguinte");
        keycloak.ChamadasAoToken().Select(corpo => corpo["refresh_token"]).ShouldBe([SessaoTeste.RefreshToken, "refresh-token-novo"]);
    }

    [Fact]
    public async Task DeveDevolverNulo_QuandoOKeycloakRecusarARenovacao()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.RecusarOToken();
        var relogio = new FakeTimeProvider(Agora);
        await using var host = await WebTeste.IniciarAsync(infraestrutura, keycloak, relogio);
        await using var escopo = host.Services.CreateAsyncScope();
        var tokens = new CircuitTokenStore(AcessoAoHttp(host, escopo), Renovador(host), relogio);
        var cancelamento = TestContext.Current.CancellationToken;

        var doInicio = await tokens.ObterAccessTokenAsync(cancelamento);
        relogio.Advance(TimeSpan.FromSeconds(270));
        var naRecusa = await tokens.ObterAccessTokenAsync(cancelamento);
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", keycloak.CriarIdToken("admin.teste", SessaoTeste.SoHubAdmin), 300);
        var depoisDaRecusa = await tokens.ObterAccessTokenAsync(cancelamento);

        doInicio.ShouldBe(SessaoTeste.AccessToken);
        naRecusa.ShouldBeNull();
        depoisDaRecusa.ShouldBeNull();
        keycloak.ChamadasAoToken().ShouldHaveSingleItem()["refresh_token"].ShouldBe(SessaoTeste.RefreshToken);
    }

    [Fact]
    public async Task DeveLerOHttpContextUmaVezSo_QuandoObterOTokenDeNovo()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", keycloak.CriarIdToken("admin.teste", SessaoTeste.SoHubAdmin), 300);
        var relogio = new FakeTimeProvider(Agora);
        await using var host = await WebTeste.IniciarAsync(infraestrutura, keycloak, relogio);
        await using var escopo = host.Services.CreateAsyncScope();
        await using var escopoDeOutraRequisicao = host.Services.CreateAsyncScope();
        var acessoAoHttp = AcessoAoHttp(host, escopo);
        var tokens = new CircuitTokenStore(acessoAoHttp, Renovador(host), relogio);
        var cancelamento = TestContext.Current.CancellationToken;

        var doInicio = await tokens.ObterAccessTokenAsync(cancelamento);
        acessoAoHttp.HttpContext = null;
        var semOHttpContext = await tokens.ObterAccessTokenAsync(cancelamento);
        acessoAoHttp.HttpContext = ContextoDaSessao(host, escopoDeOutraRequisicao, "refresh-token-de-outra-sessao");
        relogio.Advance(TimeSpan.FromMinutes(5));
        var renovado = await tokens.ObterAccessTokenAsync(cancelamento);

        doInicio.ShouldBe(SessaoTeste.AccessToken);
        semOHttpContext.ShouldBe(SessaoTeste.AccessToken);
        renovado.ShouldBe("access-token-novo");
        keycloak.ChamadasAoToken().ShouldHaveSingleItem()["refresh_token"].ShouldBe(SessaoTeste.RefreshToken);
    }

    [Fact]
    public async Task DeveRenovarUmaVezSo_QuandoDuasConsultasPediremOTokenAoMesmoTempo()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", keycloak.CriarIdToken("admin.teste", SessaoTeste.SoHubAdmin), 300);
        var relogio = new FakeTimeProvider(Agora);
        await using var host = await WebTeste.IniciarAsync(infraestrutura, keycloak, relogio);
        await using var escopo = host.Services.CreateAsyncScope();
        var tokens = new CircuitTokenStore(AcessoAoHttp(host, escopo), Renovador(host), relogio);
        var cancelamento = TestContext.Current.CancellationToken;
        await tokens.ObterAccessTokenAsync(cancelamento);
        relogio.Advance(TimeSpan.FromMinutes(5));

        var obtidos = await Task.WhenAll(tokens.ObterAccessTokenAsync(cancelamento), tokens.ObterAccessTokenAsync(cancelamento));

        obtidos.ShouldBe(["access-token-novo", "access-token-novo"]);
        keycloak.ChamadasAoToken().ShouldHaveSingleItem();
    }

    [Fact]
    public async Task DeveCancelarSemErroDeDescarte_QuandoOCircuitoTerminarDuranteARenovacao()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", keycloak.CriarIdToken("admin.teste", SessaoTeste.SoHubAdmin), 300, atraso: TimeSpan.FromSeconds(5));
        var relogio = new FakeTimeProvider(Agora);
        await using var host = await WebTeste.IniciarAsync(infraestrutura, keycloak, relogio);
        await using var escopo = host.Services.CreateAsyncScope();
        var tokens = new CircuitTokenStore(AcessoAoHttp(host, escopo), Renovador(host), relogio);
        using var circuito = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await tokens.ObterAccessTokenAsync(circuito.Token);
        relogio.Advance(TimeSpan.FromMinutes(5));

        // O circuito termina com a renovação esperando o Keycloak: o scope descarta o que for descartável e cancela.
        var renovacao = tokens.ObterAccessTokenAsync(circuito.Token);
        await Task.Delay(TimeSpan.FromMilliseconds(500), TestContext.Current.CancellationToken);
        ((object)tokens as IDisposable)?.Dispose();
        await circuito.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => renovacao);
    }

    private static HttpContextAccessor AcessoAoHttp(IAlbaHost host, AsyncServiceScope escopo) =>
        new() { HttpContext = ContextoDaSessao(host, escopo, SessaoTeste.RefreshToken) };

    // A requisição que abre o circuito: chega com o cookie da sessão e passa pelo handler de cookie do Web.
    private static DefaultHttpContext ContextoDaSessao(IAlbaHost host, AsyncServiceScope escopo, string refreshToken)
    {
        var contexto = new DefaultHttpContext { RequestServices = escopo.ServiceProvider };
        contexto.Request.Headers.Cookie = SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.SoHubAdmin, TimeSpan.FromMinutes(5), refreshToken);

        return contexto;
    }

    private static OidcTokenRefresher Renovador(IAlbaHost host) => host.Services.GetRequiredService<OidcTokenRefresher>();
}
