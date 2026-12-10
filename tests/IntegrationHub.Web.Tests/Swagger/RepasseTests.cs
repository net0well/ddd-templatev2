using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using Alba;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Web.Tests.Swagger;

// O Web (Development) repassa para a Api falsa as chamadas que a tela do Swagger faz, com a sessão de teste no cookie.
public sealed class RepasseTests(Infraestrutura infraestrutura)
{
    private const string Admin = "admin.teste";

    [Fact]
    public async Task DeveRepassarComOTokenDoUsuarioEDevolverARespostaDaApi_QuandoChamarAApi()
    {
        const string Enviado = """{"contas":[{"id":"001000000000001AAA","nome":"Conta Teste"}]}""";
        const string DaApi = """{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.10","title":"Conflito","status":409}""";
        using var api = new ApiFalsa(409, DaApi, "application/problem+json");
        await using var host = await IniciarAsync(api.Url);
        using var cliente = host.Server.CreateClient();

        using var resposta = await EnviarAsync(cliente, HttpMethod.Post, "/api/v1/contas/atualizacoes-em-lote?origem=swagger&nome=Jo%C3%A3o%20Silva",
            SessaoTeste.Cookie(host, Admin, SessaoTeste.SoHubAdmin), Enviado);
        var corpo = await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        var chamada = api.Chamadas.ShouldHaveSingleItem();
        chamada.Method.ShouldBe("POST");
        new Uri(chamada.Url).PathAndQuery.ShouldBe("/api/v1/contas/atualizacoes-em-lote?origem=swagger&nome=Jo%C3%A3o%20Silva");
        chamada.Body.ShouldBe(Enviado);
        chamada.Headers!["Authorization"].ShouldBe(["Bearer " + SessaoTeste.AccessToken]);
        resposta.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        resposta.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        corpo.ShouldBe(DaApi);
        // A resposta repassada não traz nenhum token da sessão, nem no corpo nem nos cabeçalhos.
        var cabecalhos = string.Join('\n', resposta.Headers.Concat(resposta.Content.Headers).SelectMany(cabecalho => cabecalho.Value));
        foreach (var token in new[] { SessaoTeste.AccessToken, SessaoTeste.RefreshToken, SessaoTeste.IdToken })
        {
            corpo.ShouldNotContain(token);
            cabecalhos.ShouldNotContain(token);
        }
    }

    [Fact]
    public async Task DeveRepassarSoApiESwaggerJson_QuandoChamarOutrosCaminhos()
    {
        using var api = new ApiFalsa(200, "{}");
        await using var host = await IniciarAsync(api.Url);
        using var cliente = host.Server.CreateClient();
        var sessao = SessaoTeste.Cookie(host, Admin, SessaoTeste.SoHubAdmin);
        string[] foraDoRepasse =
        [
            "/hangfire", "/health", "/alive", "/status", "/apis/v1/status", "/swagger/index.html", "/swagger/v1/outro.json",
            "/swagger/v1/v2/swagger.json",
        ];

        foreach (var caminho in foraDoRepasse)
            (await EnviarAsync(cliente, HttpMethod.Get, caminho, sessao)).Dispose();
        using var json = await EnviarAsync(cliente, HttpMethod.Get, "/swagger/v1/swagger.json", sessao);
        using var daApi = await EnviarAsync(cliente, HttpMethod.Get, "/api/v1/status", sessao);

        api.Chamadas.Select(chamada => chamada.Path).ShouldBe(["/swagger/v1/swagger.json", "/api/v1/status"]);
        json.StatusCode.ShouldBe(HttpStatusCode.OK);
        daApi.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task DeveTirarCookiesEAuthorizationDoNavegador_QuandoRepassar()
    {
        const string TokenDoNavegador = "token-falso-do-navegador";
        using var api = new ApiFalsa(200, "{}");
        await using var host = await IniciarAsync(api.Url);
        using var cliente = host.Server.CreateClient();
        var sessao = SessaoTeste.Cookie(host, Admin, SessaoTeste.SoHubAdmin);

        using var resposta = await EnviarAsync(cliente, HttpMethod.Get, "/api/v1/status", sessao + "; tema=escuro; tema-sistema=claro", autorizacao: TokenDoNavegador);

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cabecalhos = api.Chamadas.ShouldHaveSingleItem().Headers!;
        cabecalhos.Keys.Where(nome => nome.Equals(HeaderNames.Cookie, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty();
        cabecalhos["Authorization"].ShouldBe(["Bearer " + SessaoTeste.AccessToken]);
        var valores = string.Join('\n', cabecalhos.SelectMany(cabecalho => cabecalho.Value));
        valores.ShouldNotContain(TokenDoNavegador);
        valores.ShouldNotContain(sessao.Split('=', 2)[1]);
        valores.ShouldNotContain("tema=escuro");
    }

    [Theory]
    [InlineData("/api/v1/status")]
    [InlineData("/swagger/v1/swagger.json")]
    public async Task DeveResponder401SemChamarAApi_QuandoNaoHouverSessao(string caminho)
    {
        using var api = new ApiFalsa(200, "{}");
        await using var host = await IniciarAsync(api.Url);
        using var cliente = host.Server.CreateClient();

        using var resposta = await EnviarAsync(cliente, HttpMethod.Get, caminho, cookie: null);

        resposta.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        resposta.Headers.Location.ShouldBeNull();
        api.Chamadas.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/api/v1/status")]
    [InlineData("/swagger/v1/swagger.json")]
    public async Task DeveResponder403SemChamarAApi_QuandoOUsuarioNaoTiverHubAdmin(string caminho)
    {
        using var api = new ApiFalsa(200, "{}");
        await using var host = await IniciarAsync(api.Url);
        using var cliente = host.Server.CreateClient();

        using var resposta = await EnviarAsync(cliente, HttpMethod.Get, caminho, SessaoTeste.Cookie(host, "consulta.teste", SessaoTeste.SemHubAdmin));

        resposta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        resposta.Headers.Location.ShouldBeNull();
        api.Chamadas.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponderPelaPolicy_QuandoOCaminhoTerminarComBarra()
    {
        using var api = new ApiFalsa(200, "{}");
        await using var host = await IniciarAsync(api.Url);
        using var cliente = host.Server.CreateClient();
        var semPapel = SessaoTeste.Cookie(host, "consulta.teste", SessaoTeste.SemHubAdmin);

        foreach (var caminho in new[] { "/swagger/v1/swagger.json/", "/api/v1/status/" })
        {
            using var semSessao = await EnviarAsync(cliente, HttpMethod.Get, caminho, cookie: null);
            using var semHubAdmin = await EnviarAsync(cliente, HttpMethod.Get, caminho, semPapel);

            semSessao.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, caminho);
            semSessao.Headers.Location.ShouldBeNull(caminho);
            semHubAdmin.StatusCode.ShouldBe(HttpStatusCode.Forbidden, caminho);
            semHubAdmin.Headers.Location.ShouldBeNull(caminho);
        }
        // A página continua levando ao login do Keycloak e à página de acesso negado.
        using var paginaSemSessao = await EnviarAsync(cliente, HttpMethod.Get, "/swagger/index.html", cookie: null);
        using var paginaSemHubAdmin = await EnviarAsync(cliente, HttpMethod.Get, "/swagger/index.html", semPapel);

        paginaSemSessao.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        paginaSemSessao.Headers.Location.ShouldNotBeNull().GetLeftPart(UriPartial.Path).ShouldBe(infraestrutura.Keycloak.EnderecoDeAutorizacao);
        paginaSemHubAdmin.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        paginaSemHubAdmin.Headers.Location.ShouldNotBeNull().AbsolutePath.ShouldBe("/acesso-negado");
        api.Chamadas.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("/api/v1/status", null)]
    [InlineData("/api/v1/status", "0")]
    [InlineData("/swagger/v1/swagger.json", null)]
    public async Task DeveResponder403SemChamarAApi_QuandoFaltarOCabecalhoXCsrf(string caminho, string? csrf)
    {
        using var api = new ApiFalsa(200, "{}");
        await using var host = await IniciarAsync(api.Url);
        using var cliente = host.Server.CreateClient();

        using var resposta = await EnviarAsync(cliente, HttpMethod.Get, caminho, SessaoTeste.Cookie(host, Admin, SessaoTeste.SoHubAdmin), csrf: csrf);

        resposta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        api.Chamadas.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder502_QuandoAApiRecusarAConexao()
    {
        var porta = PortaFechada();
        await using var host = await IniciarAsync($"http://127.0.0.1:{porta}");
        using var cliente = host.Server.CreateClient();

        using var resposta = await EnviarAsync(cliente, HttpMethod.Get, "/api/v1/status", SessaoTeste.Cookie(host, Admin, SessaoTeste.SoHubAdmin));

        resposta.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        // Sem pilha nem mensagem interna: o corpo vem vazio.
        (await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveChamarAApiUmaVezSo_QuandoAApiFalhar()
    {
        const string DaApi = """{"title":"Erro interno","status":500}""";
        using var api = new ApiFalsa(500, DaApi, "application/problem+json");
        await using var host = await IniciarAsync(api.Url);
        using var cliente = host.Server.CreateClient();

        using var resposta = await EnviarAsync(cliente, HttpMethod.Get, "/api/v1/status", SessaoTeste.Cookie(host, Admin, SessaoTeste.SoHubAdmin));

        resposta.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe(DaApi);
        api.Chamadas.ShouldHaveSingleItem();
    }

    private Task<IAlbaHost> IniciarAsync(string urlDaApi) =>
        WebTeste.IniciarAsync(infraestrutura, builder => builder.UseSetting("Api:UrlBase", urlDaApi));

    // Como a tela do Swagger chama: com o cookie da sessão e o X-CSRF que o interceptor põe.
    private static Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, HttpMethod metodo, string caminho, string? cookie,
        string? corpo = null, string? csrf = "1", string? autorizacao = null)
    {
        var requisicao = new HttpRequestMessage(metodo, caminho);
        if (cookie is not null)
            requisicao.Headers.Add(HeaderNames.Cookie, cookie);
        if (csrf is not null)
            requisicao.Headers.Add("X-CSRF", csrf);
        if (autorizacao is not null)
            requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", autorizacao);
        if (corpo is not null)
            requisicao.Content = new StringContent(corpo, Encoding.UTF8, "application/json");

        return cliente.SendAsync(requisicao, TestContext.Current.CancellationToken);
    }

    // Porta livre que ninguém escuta: a conexão é recusada.
    private static int PortaFechada()
    {
        using var ouvinte = new TcpListener(IPAddress.Loopback, 0);
        ouvinte.Start();
        var porta = ((IPEndPoint)ouvinte.LocalEndpoint).Port;
        ouvinte.Stop();

        return porta;
    }
}
