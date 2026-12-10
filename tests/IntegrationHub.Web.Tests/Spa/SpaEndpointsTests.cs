using Alba;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Web.Tests.Spa;

// O Web entrega o build de teste do app (o wwwroot que o WebTeste aponta), sempre com sessão.
public sealed class SpaEndpointsTests(Infraestrutura infraestrutura, WebTeste web) : IClassFixture<WebTeste>
{
    private static readonly string[] RotasDoApp = ["/rest", "/acesso-negado", "/nao-encontrada", "/qualquer-coisa"];

    [Fact]
    public async Task DeveEntregarOIndexDoApp_QuandoAbrirUmaRotaDoApp()
    {
        var admin = SessaoTeste.Cookie(web.Host, "admin.teste", SessaoTeste.SoHubAdmin);
        var semHubAdmin = SessaoTeste.Cookie(web.Host, "consulta.teste", SessaoTeste.SemHubAdmin);

        foreach (var sessao in new[] { admin, semHubAdmin })
        {
            foreach (var rota in RotasDoApp)
            {
                // Quem não tem o papel também recebe o app: o guard dele mostra o acesso negado, e o repasse barra os dados.
                var resultado = await AbrirAsync(rota, sessao, 200);

                (await resultado.ReadAsTextAsync()).ShouldBe(Infraestrutura.IndexDoApp, rota);
                resultado.Context.Response.ContentType.ShouldNotBeNull().ShouldStartWith("text/html", customMessage: rota);
            }
        }
        // A regra é do próprio endpoint que entrega o app (o de fallback), não só da FallbackPolicy.
        var doApp = FallbackDoApp(web.Host);
        doApp.Metadata.GetOrderedMetadata<IAuthorizeData>().ShouldNotBeEmpty();
        doApp.Metadata.GetMetadata<IAllowAnonymous>().ShouldBeNull();
    }

    [Fact]
    public async Task DeveRedirecionarParaOLoginEVoltarARota_QuandoNaoHouverSessao()
    {
        foreach (var rota in RotasDoApp.Append("/rest?aba=dependencias"))
        {
            var resultado = await AbrirAsync(rota, sessao: null, 302);

            var destino = new Uri(resultado.Context.Response.Headers.Location.ToString());
            var parametros = QueryHelpers.ParseQuery(destino.Query);
            destino.GetLeftPart(UriPartial.Path).ShouldBe(infraestrutura.Keycloak.EnderecoDeAutorizacao, rota);
            parametros["response_type"].ToString().ShouldBe("code", rota);
            parametros["code_challenge"].ToString().ShouldNotBeNullOrWhiteSpace(rota);
            parametros["code_challenge_method"].ToString().ShouldBe("S256", rota);
            // Depois do login, o Web devolve o navegador à rota pedida, guardada no state do desafio.
            OpcoesDoOidc().StateDataFormat.Unprotect(parametros["state"].ToString()).ShouldNotBeNull(rota).RedirectUri.ShouldBe(rota);
            (await resultado.ReadAsTextAsync()).ShouldNotContain("ih-root", customMessage: rota);
        }
    }

    [Fact]
    public async Task DeveServirOIndexSemCacheEOsArquivosComHashComCacheLongo_QuandoPedirOBuild()
    {
        var sessao = SessaoTeste.Cookie(web.Host, "admin.teste", SessaoTeste.SoHubAdmin);

        var rota = await AbrirAsync("/rest", sessao, 200);
        var index = await AbrirAsync("/index.html", sessao, 200);
        var comHash = await AbrirAsync("/" + Infraestrutura.ArquivoComHash, sessao, 200);
        var semHash = await AbrirAsync("/" + Infraestrutura.ArquivoSemHash, sessao, 200);

        rota.Context.Response.Headers.CacheControl.ToString().ShouldBe("no-cache");
        index.Context.Response.Headers.CacheControl.ToString().ShouldBe("no-cache");
        (await index.ReadAsTextAsync()).ShouldBe(Infraestrutura.IndexDoApp);
        comHash.Context.Response.Headers.CacheControl.ToString().ShouldBe("public, max-age=31536000, immutable");
        comHash.Context.Response.ContentType.ShouldNotBeNull().ShouldContain("javascript");
        (await comHash.ReadAsTextAsync()).ShouldBe(Infraestrutura.ConteudoComHash);
        // Sem hash no nome, o arquivo pode mudar no build seguinte: nada de cache longo.
        semHash.Context.Response.Headers.CacheControl.ToString().ShouldNotContain("immutable");
        semHash.Context.Response.Headers.CacheControl.ToString().ShouldNotContain("max-age=31536000");
    }

    [Fact]
    public async Task DeveExigirSessaoNosArquivosDoBuild_QuandoNaoHouverSessao()
    {
        foreach (var arquivo in new[] { "/" + Infraestrutura.ArquivoComHash, "/" + Infraestrutura.ArquivoSemHash, "/index.html" })
        {
            var resultado = await AbrirAsync(arquivo, sessao: null, 302);

            new Uri(resultado.Context.Response.Headers.Location.ToString()).GetLeftPart(UriPartial.Path)
                .ShouldBe(infraestrutura.Keycloak.EnderecoDeAutorizacao, arquivo);
            var corpo = await resultado.ReadAsTextAsync();
            corpo.ShouldNotContain(Infraestrutura.ConteudoComHash, customMessage: arquivo);
            corpo.ShouldNotContain("ih-root", customMessage: arquivo);
        }
    }

    private Task<IScenarioResult> AbrirAsync(string caminho, string? sessao, int status) =>
        web.Host.Scenario(cenario =>
        {
            cenario.Get.Url(caminho);
            if (sessao is not null)
                cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.StatusCodeShouldBe(status);
        });

    // O endpoint que atende o que nenhum outro atende.
    private static RouteEndpoint FallbackDoApp(IAlbaHost host) =>
        host.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Order == int.MaxValue)
            .ShouldHaveSingleItem();

    private OpenIdConnectOptions OpcoesDoOidc() =>
        web.Host.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(OpenIdConnectDefaults.AuthenticationScheme);
}
