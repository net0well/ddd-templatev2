using Alba;
using IntegrationHub.Web.Status;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace IntegrationHub.Web.Tests.Status;

// A consulta sai do contêiner do Web, como na página: o circuito começa numa requisição com o cookie da sessão (access
// token vencendo em 5 min), e a Api e o Keycloak são falsos.
public sealed class ConsultaDeStatusTests(Infraestrutura infraestrutura)
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 9, 23, 40, 12, TimeSpan.Zero);

    private const string RespostaDaApi = """
        {
          "aplicacao": "IntegrationHub",
          "ambiente": "Production",
          "versao": "1.0.0+0de3ba1",
          "dataDaVersao": "2026-12-09T21:14:03+00:00",
          "dependencias": [ { "nome": "PostgreSQL", "situacao": "Conectado", "tempoDeRespostaEmMs": 12 } ],
          "conectores": [ "Salesforce" ]
        }
        """;

    [Fact]
    public async Task DeveDevolverOkComOStatusEAHoraDaVerificacao_QuandoAApiResponder()
    {
        using var keycloak = new KeycloakFalso();
        using var api = ApiFalsa(200, RespostaDaApi);
        var relogio = new FakeTimeProvider(Agora);
        await using var host = await IniciarAsync(keycloak, api, relogio);
        await using var escopo = host.Services.CreateAsyncScope();
        var consulta = ConsultaDoCircuito(host, escopo);
        var cancelamento = TestContext.Current.CancellationToken;

        var primeira = await consulta.ConsultarAsync(cancelamento);
        relogio.Advance(TimeSpan.FromSeconds(30));
        var segunda = await consulta.ConsultarAsync(cancelamento);

        primeira.Situacao.ShouldBe(SituacaoDaConsulta.Ok);
        primeira.VerificadoEm.ShouldBe(Agora);
        var status = primeira.Status.ShouldNotBeNull();
        status.Aplicacao.ShouldBe("IntegrationHub");
        status.Ambiente.ShouldBe("Production");
        status.Dependencias.ShouldBe([new DependenciaDaApi("PostgreSQL", "Conectado", 12)]);
        segunda.Situacao.ShouldBe(SituacaoDaConsulta.Ok);
        segunda.VerificadoEm.ShouldBe(Agora.AddSeconds(30));
        TokensRecebidosPelaApi(api).ShouldBe(["Bearer " + SessaoDeTeste.AccessToken, "Bearer " + SessaoDeTeste.AccessToken]);
    }

    [Fact]
    public async Task DeveDevolverApiIndisponivelComAHoraDaVerificacao_QuandoAApiNaoResponder()
    {
        using var keycloak = new KeycloakFalso();
        using var api = ApiFalsa(503, "");
        var relogio = new FakeTimeProvider(Agora);
        await using var host = await IniciarAsync(keycloak, api, relogio);
        await using var escopo = host.Services.CreateAsyncScope();
        var consulta = ConsultaDoCircuito(host, escopo);

        var resultado = await consulta.ConsultarAsync(TestContext.Current.CancellationToken);

        resultado.ShouldBe(new ResultadoDaConsulta(SituacaoDaConsulta.ApiIndisponivel, null, Agora));
        TokensRecebidosPelaApi(api).ShouldBe(["Bearer " + SessaoDeTeste.AccessToken]);
    }

    [Fact]
    public async Task DeveDevolverApiIndisponivelSemEncerrarASessao_QuandoOKeycloakEstiverForaAntesDeOWebLerODiscovery()
    {
        using var keycloak = new KeycloakFalso();
        using var api = ApiFalsa(200, RespostaDaApi);
        var relogio = new FakeTimeProvider(Agora);
        await using var host = await IniciarAsync(keycloak, api, relogio);
        await using var escopo = host.Services.CreateAsyncScope();
        var consulta = ConsultaDoCircuito(host, escopo);
        var cancelamento = TestContext.Current.CancellationToken;

        // O Web reiniciou depois do login: o circuito começa com o cookie válido, sem precisar do Keycloak, e o endereço
        // de token dele ainda não foi lido quando o Keycloak cai.
        var inicio = await consulta.ConsultarAsync(cancelamento);
        keycloak.Desligar();
        relogio.Advance(TimeSpan.FromMinutes(5));
        var semKeycloak = await consulta.ConsultarAsync(cancelamento);
        keycloak.Religar();
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", "id-token-novo", 300);
        relogio.Advance(TimeSpan.FromSeconds(30));
        var comKeycloakDeVolta = await consulta.ConsultarAsync(cancelamento);

        inicio.Situacao.ShouldBe(SituacaoDaConsulta.Ok);
        semKeycloak.ShouldBe(new ResultadoDaConsulta(SituacaoDaConsulta.ApiIndisponivel, null, Agora.AddMinutes(5)));
        comKeycloakDeVolta.Situacao.ShouldBe(SituacaoDaConsulta.Ok);
        TokensRecebidosPelaApi(api).ShouldBe(["Bearer " + SessaoDeTeste.AccessToken, "Bearer access-token-novo"]);
        keycloak.ChamadasAoToken().ShouldHaveSingleItem()["refresh_token"].ShouldBe(SessaoDeTeste.RefreshToken);
    }

    [Fact]
    public async Task DeveDevolverSessaoEncerradaSemChamarAApi_QuandoOKeycloakRecusarARenovacao()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.RecusarOToken();
        using var api = ApiFalsa(200, RespostaDaApi);
        var relogio = new FakeTimeProvider(Agora);
        await using var host = await IniciarAsync(keycloak, api, relogio);
        await using var escopo = host.Services.CreateAsyncScope();
        var consulta = ConsultaDoCircuito(host, escopo);
        var cancelamento = TestContext.Current.CancellationToken;

        var comTokenValido = await consulta.ConsultarAsync(cancelamento);
        relogio.Advance(TimeSpan.FromMinutes(5));
        var naRecusa = await consulta.ConsultarAsync(cancelamento);

        comTokenValido.Situacao.ShouldBe(SituacaoDaConsulta.Ok);
        naRecusa.ShouldBe(new ResultadoDaConsulta(SituacaoDaConsulta.SessaoEncerrada, null, Agora.AddMinutes(5)));
        TokensRecebidosPelaApi(api).ShouldBe(["Bearer " + SessaoDeTeste.AccessToken]);
        keycloak.ChamadasAoToken().ShouldHaveSingleItem()["refresh_token"].ShouldBe(SessaoDeTeste.RefreshToken);
    }

    [Fact]
    public async Task DeveDevolverApiIndisponivelSemEncerrarASessao_QuandoOKeycloakNaoResponder()
    {
        using var keycloak = new KeycloakFalso();
        keycloak.ResponderAoToken("access-token-novo", "refresh-token-novo", "id-token-novo", 300);
        using var api = ApiFalsa(200, RespostaDaApi);
        var relogio = new FakeTimeProvider(Agora);
        await using var host = await IniciarAsync(keycloak, api, relogio);
        await using var escopo = host.Services.CreateAsyncScope();
        var consulta = ConsultaDoCircuito(host, escopo);
        var cancelamento = TestContext.Current.CancellationToken;

        // O circuito já renovou uma vez com o Keycloak de pé (o Web conhece o endereço de token dele).
        relogio.Advance(TimeSpan.FromMinutes(5));
        var renovada = await consulta.ConsultarAsync(cancelamento);
        keycloak.Desligar();
        relogio.Advance(TimeSpan.FromMinutes(5));
        var semKeycloak = await consulta.ConsultarAsync(cancelamento);
        keycloak.Religar();
        keycloak.ResponderAoToken("access-token-seguinte", "refresh-token-seguinte", "id-token-seguinte", 300);
        relogio.Advance(TimeSpan.FromSeconds(30));
        var comKeycloakDeVolta = await consulta.ConsultarAsync(cancelamento);

        renovada.Situacao.ShouldBe(SituacaoDaConsulta.Ok);
        semKeycloak.ShouldBe(new ResultadoDaConsulta(SituacaoDaConsulta.ApiIndisponivel, null, Agora.AddMinutes(10)));
        comKeycloakDeVolta.Situacao.ShouldBe(SituacaoDaConsulta.Ok);
        comKeycloakDeVolta.VerificadoEm.ShouldBe(Agora.AddMinutes(10).AddSeconds(30));
        comKeycloakDeVolta.Status.ShouldNotBeNull().Aplicacao.ShouldBe("IntegrationHub");
        TokensRecebidosPelaApi(api).ShouldBe(["Bearer access-token-novo", "Bearer access-token-seguinte"]);
        // A sessão continuou: a renovação seguinte usou o refresh token que o circuito já tinha.
        keycloak.ChamadasAoToken().ShouldHaveSingleItem()["refresh_token"].ShouldBe("refresh-token-novo");
    }

    private Task<IAlbaHost> IniciarAsync(KeycloakFalso keycloak, WireMockServer api, TimeProvider relogio) =>
        WebDeTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseSetting("Autenticacao:Authority", keycloak.Authority);
            builder.UseSetting("Api:UrlBase", api.Url);
            builder.ConfigureTestServices(servicos => servicos.AddSingleton(relogio));
        });

    // Põe a requisição que abre o circuito no IHttpContextAccessor do Web (o TokensDoCircuito copia a sessão dela na
    // primeira consulta) e pega a consulta do escopo do circuito.
    private static IConsultaDeStatus ConsultaDoCircuito(IAlbaHost host, AsyncServiceScope escopo)
    {
        var contexto = new DefaultHttpContext { RequestServices = escopo.ServiceProvider };
        contexto.Request.Headers.Cookie = SessaoDeTeste.Cookie(host, "admin.teste", SessaoDeTeste.SoHubAdmin);
        host.Services.GetRequiredService<IHttpContextAccessor>().HttpContext = contexto;

        return escopo.ServiceProvider.GetRequiredService<IConsultaDeStatus>();
    }

    private static WireMockServer ApiFalsa(int status, string corpo)
    {
        var api = WireMockServer.Start();
        api.Given(Request.Create().WithPath("/api/v1/status").UsingGet())
            .RespondWith(Response.Create().WithStatusCode(status).WithHeader("Content-Type", "application/json").WithBody(corpo));

        return api;
    }

    private static List<string> TokensRecebidosPelaApi(WireMockServer api) =>
        api.LogEntries.Select(entrada => entrada.RequestMessage.ShouldNotBeNull().Headers!["Authorization"].ShouldHaveSingleItem()).ToList();
}
