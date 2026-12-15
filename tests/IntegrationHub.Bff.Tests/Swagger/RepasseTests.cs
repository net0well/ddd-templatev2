using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using Alba;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Bff.Tests.Swagger;

// O BFF (Development) repassa para a Api falsa as chamadas que a tela do Swagger faz, com a sessão de teste no cookie.
public sealed class RepasseTests(Infraestrutura infraestrutura)
{
    private const string Admin = "admin.teste";
    private const string Analista = "consulta.teste";

    [Fact]
    public async Task DeveRepassarComOTokenDoUsuarioEDevolverARespostaDaApi_QuandoChamarAApi()
    {
        const string Enviado = """{"contas":[{"id":"001000000000001AAA","nome":"Conta Teste"}]}""";
        const string DaApi = """{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.10","title":"Conflito","status":409}""";
        using var api = new ApiFalsa(409, DaApi, "application/problem+json");
        await using var host = await IniciarAsync(api.Url);
        using var cliente = host.Server.CreateClient();

        using var resposta = await EnviarAsync(cliente, HttpMethod.Post, "/api/v1/contas/atualizacoes-em-lote?origem=swagger&nome=Jo%C3%A3o%20Silva",
            SessaoTeste.Cookie(host, Admin, SessaoTeste.PapeisAdmin), Enviado);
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
        var sessao = SessaoTeste.Cookie(host, Admin, SessaoTeste.PapeisAdmin);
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
        var sessao = SessaoTeste.Cookie(host, Admin, SessaoTeste.PapeisAdmin);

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

    [Fact]
    public async Task DeveRepassarAApi_QuandoASessaoTiverSoHubAnalista()
    {
        const string DaApi = """{"aplicacao":"IntegrationHub"}""";
        using var api = new ApiFalsa(200, DaApi);
        await using var host = await IniciarAsync(api.Url);
        using var cliente = host.Server.CreateClient();

        using var resposta = await EnviarAsync(cliente, HttpMethod.Get, "/api/v1/status", SessaoTeste.Cookie(host, Analista, SessaoTeste.PapeisAnalista));

        resposta.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe(DaApi);
        var chamada = api.Chamadas.ShouldHaveSingleItem();
        chamada.Path.ShouldBe("/api/v1/status");
        chamada.Headers!["Authorization"].ShouldBe(["Bearer " + SessaoTeste.AccessToken]);
    }

    [Theory]
    [InlineData("GET", "/api/v1/status")]
    [InlineData("POST", "/api/v1/usuarios")]
    public async Task DeveResponder403SemChamarAApi_QuandoASessaoNaoTiverHubAnalista(string metodo, string caminho)
    {
        using var api = new ApiFalsa(200, "{}");
        await using var host = await IniciarAsync(api.Url);
        using var cliente = host.Server.CreateClient();

        using var resposta = await EnviarAsync(cliente, new HttpMethod(metodo), caminho, SessaoTeste.Cookie(host, "sem.papel", SessaoTeste.SemPapelHub));

        resposta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        resposta.Headers.Location.ShouldBeNull();
        api.Chamadas.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder403SemChamarAApi_QuandoUmAnalistaPedirOJsonDoSwagger()
    {
        using var api = new ApiFalsa(200, "{}");
        await using var host = await IniciarAsync(api.Url);
        using var cliente = host.Server.CreateClient();

        using var resposta = await EnviarAsync(cliente, HttpMethod.Get, "/swagger/v1/swagger.json", SessaoTeste.Cookie(host, Analista, SessaoTeste.PapeisAnalista));

        resposta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        resposta.Headers.Location.ShouldBeNull();
        api.Chamadas.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveDevolverO403DaApiSemMudanca_QuandoUmAnalistaChamarRotaDeHubAdmin()
    {
        const string DaApi = """{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Acesso negado","status":403,"codigo":"comum.acesso_negado","traceId":"00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01"}""";
        using var api = new ApiFalsa(403, DaApi, "application/problem+json");
        await using var host = await IniciarAsync(api.Url);
        using var cliente = host.Server.CreateClient();

        using var resposta = await EnviarAsync(cliente, HttpMethod.Post, "/api/v1/usuarios", SessaoTeste.Cookie(host, Analista, SessaoTeste.PapeisAnalista),
            """{"nome":"Ana","sobrenome":"Teste","email":"ana.teste@exemplo.com","perfil":"Analista"}""");

        resposta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        resposta.Headers.Location.ShouldBeNull();
        resposta.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        (await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe(DaApi);
        var chamada = api.Chamadas.ShouldHaveSingleItem();
        chamada.Method.ShouldBe("POST");
        chamada.Path.ShouldBe("/api/v1/usuarios");
    }

    // Só o hub.admin atualiza no Salesforce: o 403 da Api chega ao analista sem mudança.
    [Fact]
    public async Task DeveDevolverO403DaApiSemMudanca_QuandoUmAnalistaChamarUmPatchDoSalesforce()
    {
        const string DaApi = """{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.4","title":"Acesso negado","status":403,"codigo":"comum.acesso_negado","traceId":"00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01"}""";
        using var api = new ApiFalsa(403, DaApi, "application/problem+json");
        await using var host = await IniciarAsync(api.Url);
        using var cliente = host.Server.CreateClient();

        using var resposta = await EnviarAsync(cliente, HttpMethod.Patch, "/api/v1/contatos/003gL00001MkfZGQAZ",
            SessaoTeste.Cookie(host, Analista, SessaoTeste.PapeisAnalista), """{"cargo":"Comprador"}""");

        resposta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        resposta.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        (await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe(DaApi);
        var chamada = api.Chamadas.ShouldHaveSingleItem();
        chamada.Method.ShouldBe("PATCH");
        chamada.Path.ShouldBe("/api/v1/contatos/003gL00001MkfZGQAZ");
        chamada.Body.ShouldBe("""{"cargo":"Comprador"}""");
    }

    [Fact]
    public async Task DeveResponderPelaPolicy_QuandoOCaminhoTerminarComBarra()
    {
        using var api = new ApiFalsa(200, "{}");
        await using var host = await IniciarAsync(api.Url);
        using var cliente = host.Server.CreateClient();
        var semPapel = SessaoTeste.Cookie(host, "sem.papel", SessaoTeste.SemPapelHub);

        foreach (var caminho in new[] { "/swagger/v1/swagger.json/", "/api/v1/status/" })
        {
            using var semSessao = await EnviarAsync(cliente, HttpMethod.Get, caminho, cookie: null);
            using var semOPapel = await EnviarAsync(cliente, HttpMethod.Get, caminho, semPapel);

            semSessao.StatusCode.ShouldBe(HttpStatusCode.Unauthorized, caminho);
            semSessao.Headers.Location.ShouldBeNull(caminho);
            semOPapel.StatusCode.ShouldBe(HttpStatusCode.Forbidden, caminho);
            semOPapel.Headers.Location.ShouldBeNull(caminho);
        }
        // A página continua levando ao login do Keycloak e à página de acesso negado.
        using var paginaSemSessao = await EnviarAsync(cliente, HttpMethod.Get, "/swagger/index.html", cookie: null);
        using var paginaSemPapel = await EnviarAsync(cliente, HttpMethod.Get, "/swagger/index.html", semPapel);

        paginaSemSessao.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        paginaSemSessao.Headers.Location.ShouldNotBeNull().GetLeftPart(UriPartial.Path).ShouldBe(infraestrutura.Keycloak.EnderecoDeAutorizacao);
        paginaSemPapel.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        paginaSemPapel.Headers.Location.ShouldNotBeNull().AbsolutePath.ShouldBe("/acesso-negado");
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

        using var resposta = await EnviarAsync(cliente, HttpMethod.Get, caminho, SessaoTeste.Cookie(host, Admin, SessaoTeste.PapeisAdmin), csrf: csrf);

        resposta.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        api.Chamadas.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder502_QuandoAApiRecusarAConexao()
    {
        var porta = PortaFechada();
        await using var host = await IniciarAsync($"http://127.0.0.1:{porta}");
        using var cliente = host.Server.CreateClient();

        using var resposta = await EnviarAsync(cliente, HttpMethod.Get, "/api/v1/status", SessaoTeste.Cookie(host, Admin, SessaoTeste.PapeisAdmin));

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

        using var resposta = await EnviarAsync(cliente, HttpMethod.Get, "/api/v1/status", SessaoTeste.Cookie(host, Admin, SessaoTeste.PapeisAdmin));

        resposta.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBe(DaApi);
        api.Chamadas.ShouldHaveSingleItem();
    }

    private Task<IAlbaHost> IniciarAsync(string urlDaApi) =>
        BffTeste.IniciarAsync(infraestrutura, builder => builder.UseSetting("Api:UrlBase", urlDaApi));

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
