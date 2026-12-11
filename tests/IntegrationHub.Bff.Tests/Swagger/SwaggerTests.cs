using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Alba;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Yarp.ReverseProxy.Forwarder;

namespace IntegrationHub.Bff.Tests.Swagger;

// A tela do Swagger no BFF, com a sessão de teste no cookie. Fora do Development o Keycloak e a Api têm de ser https;
// com a sessão já aberta, nenhuma chamada vai até o Keycloak.
public sealed class SwaggerTests(Infraestrutura infraestrutura)
{
    private const string KeycloakComHttps = "https://keycloak.exemplo.com/realms/integrationhub";

    [Fact]
    public async Task DeveMostrarATelaComAsVersoesConfiguradas_QuandoOAdminAbrirOSwagger()
    {
        using var api = new ApiFalsa(200, """{"openapi":"3.0.4","info":{"title":"IntegrationHub","version":"v2"}}""");
        await using var host = await IniciarAsync("Development", api.Url, builder =>
        {
            builder.UseSetting("Swagger:Versoes:0", "v1");
            builder.UseSetting("Swagger:Versoes:1", "v2");
        });
        using var cliente = host.Server.CreateClient();
        var admin = SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin);

        using var link = await EnviarAsync(cliente, "/swagger", admin);
        using var tela = await EnviarAsync(cliente, "/swagger/index.html", admin);
        using var configuracao = await EnviarAsync(cliente, "/swagger/index.js", admin);
        var html = await tela.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var script = await configuracao.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        // O navegador busca cada documento com o X-CSRF que o interceptor põe.
        using var documento = await EnviarAsync(cliente, "/swagger/v2/swagger.json", admin, csrf: "1");
        using var semPapel = await EnviarAsync(cliente, "/swagger/index.html", SessaoTeste.Cookie(host, "consulta.teste", SessaoTeste.PapeisAnalista));

        // O link do menu (/swagger) leva à tela.
        link.StatusCode.ShouldBe(HttpStatusCode.MovedPermanently);
        new Uri(new Uri("http://localhost/swagger"), link.Headers.Location!).AbsolutePath.ShouldBe("/swagger/index.html");
        tela.StatusCode.ShouldBe(HttpStatusCode.OK);
        html.ShouldContain("<div id=\"swagger-ui\">");
        html.ShouldContain("<script src=\"index.js\"");
        configuracao.StatusCode.ShouldBe(HttpStatusCode.OK);
        var versoes = Json(script, "configObject").GetProperty("urls").EnumerateArray()
            .Select(versao => (versao.GetProperty("name").GetString(), versao.GetProperty("url").GetString()));
        versoes.ShouldBe([("v1", "/swagger/v1/swagger.json"), ("v2", "/swagger/v2/swagger.json")]);
        Json(script, "interceptors").GetProperty("RequestInterceptorFunction").GetString()
            .ShouldBe("(req) => { req.headers['X-CSRF'] = '1'; return req; }");
        // O documento é o da Api, lido pelo BFF com o token do usuário.
        documento.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await documento.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("\"version\":\"v2\"");
        var leitura = api.Chamadas.ShouldHaveSingleItem();
        leitura.Path.ShouldBe("/swagger/v2/swagger.json");
        leitura.Headers!["Authorization"].ShouldBe(["Bearer " + SessaoTeste.AccessToken]);
        // A tela não leva nenhum token da sessão ao navegador.
        foreach (var token in new[] { SessaoTeste.AccessToken, SessaoTeste.RefreshToken, SessaoTeste.IdToken })
        {
            html.ShouldNotContain(token);
            script.ShouldNotContain(token);
        }

        // Sem o hub.admin, a página de acesso negado no lugar da tela.
        semPapel.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        semPapel.Headers.Location!.AbsolutePath.ShouldBe("/acesso-negado");
    }

    [Fact]
    public async Task DeveLevarAoAcessoNegadoComOPapel_QuandoUmAnalistaAbrirOSwagger()
    {
        using var api = new ApiFalsa(200, "{}");
        await using var host = await IniciarAsync("Development", api.Url);
        using var cliente = host.Server.CreateClient();
        var analista = SessaoTeste.Cookie(host, "consulta.teste", SessaoTeste.PapeisAnalista);

        using var tela = await EnviarAsync(cliente, "/swagger/index.html", analista);

        tela.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var destino = tela.Headers.Location.ShouldNotBeNull();
        destino.AbsolutePath.ShouldBe("/acesso-negado");
        var query = QueryHelpers.ParseQuery(destino.Query);
        query["papel"].ToString().ShouldBe("hub.admin");
        query["ReturnUrl"].ToString().ShouldBe("/swagger/index.html");
        api.Chamadas.ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveServirATelaEORepasseCompleto_QuandoOAmbienteForProduction()
    {
        const string Enviado = """{"contas":[{"id":"001000000000001AAA","nome":"Conta Teste"}]}""";
        using var api = new ApiFalsa(200, """{"openapi":"3.0.4","info":{"title":"IntegrationHub","version":"v1"}}""", https: true);
        await using var host = await IniciarAsync("Production", api.Url, builder =>
            builder.ConfigureTestServices(servicos => servicos.AddSingleton<IForwarderHttpClientFactory, ForwarderHttpClientFactoryTeste>()));
        using var cliente = host.Server.CreateClient();
        var admin = SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin);

        using var tela = await EnviarAsync(cliente, "/swagger/index.html", admin);
        using var documento = await EnviarAsync(cliente, "/swagger/v1/swagger.json", admin, csrf: "1");
        using var repasse = await EnviarAsync(cliente, "/api/v1/contas/atualizacoes-em-lote", admin, csrf: "1", HttpMethod.Post, Enviado);

        tela.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await tela.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("<div id=\"swagger-ui\">");
        documento.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await documento.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("\"title\":\"IntegrationHub\"");
        repasse.StatusCode.ShouldBe(HttpStatusCode.OK);
        api.Chamadas.Count.ShouldBe(2);
        var leitura = api.Chamadas[0];
        leitura.Method.ShouldBe("GET");
        leitura.Path.ShouldBe("/swagger/v1/swagger.json");
        leitura.Headers!["Authorization"].ShouldBe(["Bearer " + SessaoTeste.AccessToken]);
        // O "Try it out" chega à Api inteiro, inclusive o que altera dados.
        var escrita = api.Chamadas[1];
        escrita.Method.ShouldBe("POST");
        escrita.Path.ShouldBe("/api/v1/contas/atualizacoes-em-lote");
        escrita.Body.ShouldBe(Enviado);
        escrita.Headers!["Authorization"].ShouldBe(["Bearer " + SessaoTeste.AccessToken]);
    }

    private Task<IAlbaHost> IniciarAsync(string ambiente, string urlDaApi, Action<IWebHostBuilder>? configurar = null) =>
        BffTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseEnvironment(ambiente);
            builder.UseSetting("Autenticacao:Authority", KeycloakComHttps);
            builder.UseSetting("Api:UrlBase", urlDaApi);
            configurar?.Invoke(builder);
        });

    private static Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, string caminho, string cookie, string? csrf = null,
        HttpMethod? metodo = null, string? corpo = null)
    {
        var requisicao = new HttpRequestMessage(metodo ?? HttpMethod.Get, caminho);
        requisicao.Headers.Add(HeaderNames.Cookie, cookie);
        if (csrf is not null)
            requisicao.Headers.Add("X-CSRF", csrf);
        if (corpo is not null)
            requisicao.Content = new StringContent(corpo, Encoding.UTF8, "application/json");

        return cliente.SendAsync(requisicao, TestContext.Current.CancellationToken);
    }

    // O objeto JSON que o script da tela atribui à variável (var nome = {...};).
    private static JsonElement Json(string script, string variavel)
    {
        var atribuicao = Regex.Match(script, $@"var {variavel} = (\{{.*\}});");
        atribuicao.Success.ShouldBeTrue($"O script da tela não tem a variável {variavel}.");

        return JsonDocument.Parse(atribuicao.Groups[1].Value).RootElement;
    }
}
