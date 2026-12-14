using Alba;
using IntegrationHub.Bff.Tests.Swagger;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Bff.Tests.Spa;

// O BFF entrega o build de teste do app (o wwwroot que o BffTeste aponta), sempre com sessão.
public sealed class SpaEndpointsTests(Infraestrutura infraestrutura, BffTeste bff) : IClassFixture<BffTeste>
{
    private static readonly string[] RotasDoApp = ["/rest", "/acesso-negado", "/nao-encontrada", "/qualquer-coisa"];

    [Fact]
    public async Task DeveEntregarOIndexDoApp_QuandoAbrirUmaRotaDoApp()
    {
        var admin = SessaoTeste.Cookie(bff.Host, "admin.teste", SessaoTeste.PapeisAdmin);
        var semHubAdmin = SessaoTeste.Cookie(bff.Host, "consulta.teste", SessaoTeste.PapeisAnalista);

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
        var doApp = FallbackDoApp(bff.Host);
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
            // Depois do login, o BFF devolve o navegador à rota pedida, guardada no state do desafio.
            OpcoesDoOidc().StateDataFormat.Unprotect(parametros["state"].ToString()).ShouldNotBeNull(rota).RedirectUri.ShouldBe(rota);
            (await resultado.ReadAsTextAsync()).ShouldNotContain("ih-root", customMessage: rota);
        }
    }

    [Fact]
    public async Task DeveServirOIndexSemCacheEOsArquivosComHashComCacheLongo_QuandoPedirOBuild()
    {
        var sessao = SessaoTeste.Cookie(bff.Host, "admin.teste", SessaoTeste.PapeisAdmin);

        var rota = await AbrirAsync("/rest", sessao, 200);
        var index = await AbrirAsync("/index.html", sessao, 200);

        rota.Context.Response.Headers.CacheControl.ToString().ShouldBe("no-cache");
        index.Context.Response.Headers.CacheControl.ToString().ShouldBe("no-cache");
        (await index.ReadAsTextAsync()).ShouldBe(Infraestrutura.IndexDoApp);
        // O main e os estilos levam o hash em maiúsculas; os chunks lazy, com letras misturadas e, no base64url, "_" e "-".
        // O cache longo é só do navegador: um cache compartilhado entregaria o arquivo sem sessão.
        foreach (var arquivo in new[]
                 {
                     Infraestrutura.ArquivoComHash, Infraestrutura.ChunkComHash, Infraestrutura.ChunkComSublinhadoNoHash,
                     Infraestrutura.ChunkComHifenNoHash,
                 })
        {
            var comHash = await AbrirAsync("/" + arquivo, sessao, 200);

            comHash.Context.Response.Headers.CacheControl.ToString().ShouldBe("private, max-age=31536000, immutable", arquivo);
            comHash.Context.Response.ContentType.ShouldNotBeNull().ShouldContain("javascript", customMessage: arquivo);
            (await comHash.ReadAsTextAsync()).ShouldBe(Infraestrutura.ConteudoComHash, arquivo);
        }
        // Sem hash no nome, o arquivo pode mudar no build seguinte: nada de cache longo, nem quando o nome termina em
        // oito letras minúsculas depois do hífen.
        foreach (var arquivo in new[] { Infraestrutura.ArquivoSemHash, Infraestrutura.FonteSemHash })
        {
            var semHash = await AbrirAsync("/" + arquivo, sessao, 200);

            semHash.Context.Response.Headers.CacheControl.ToString().ShouldNotContain("immutable", customMessage: arquivo);
            semHash.Context.Response.Headers.CacheControl.ToString().ShouldNotContain("max-age=31536000", customMessage: arquivo);
        }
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

    [Fact]
    public async Task DeveEntregarOIndex_QuandoARotaTiverPontoNoUltimoTrecho()
    {
        var sessao = SessaoTeste.Cookie(bff.Host, "admin.teste", SessaoTeste.PapeisAdmin);
        string[] extensoesDoBuild =
        [
            ".js", ".mjs", ".css", ".map", ".woff", ".woff2", ".ttf", ".svg", ".png", ".jpg", ".jpeg", ".gif", ".ico", ".txt",
            ".json", ".webmanifest",
        ];

        // Um login com ponto (joao.silva) ou um trecho com ponto é rota do app, não arquivo.
        foreach (var rota in new[] { "/usuarios/joao.silva", "/rest.antiga", "/usuarios/joao.silva?aba=dados" })
        {
            var resultado = await AbrirAsync(rota, sessao, 200);

            (await resultado.ReadAsTextAsync()).ShouldBe(Infraestrutura.IndexDoApp, rota);
            resultado.Context.Response.ContentType.ShouldNotBeNull().ShouldStartWith("text/html", customMessage: rota);
            resultado.Context.Response.Headers.CacheControl.ToString().ShouldBe("no-cache", rota);
        }
        // Arquivo do build que não existe: 404, sem o app no lugar.
        foreach (var arquivo in extensoesDoBuild.Select(extensao => "/nao-existe" + extensao)
                     .Concat(["/media/nao-existe.woff2", "/chunk-NAOEXIST.JS"]))
        {
            var resultado = await AbrirAsync(arquivo, sessao, 404);

            (await resultado.ReadAsTextAsync()).ShouldNotContain("ih-root", customMessage: arquivo);
        }
    }

    [Fact]
    public async Task DeveResponder404ComSessaoE401SemSessao_QuandoOCaminhoBffNaoExistir()
    {
        var admin = SessaoTeste.Cookie(bff.Host, "admin.teste", SessaoTeste.PapeisAdmin);
        var semHubAdmin = SessaoTeste.Cookie(bff.Host, "consulta.teste", SessaoTeste.PapeisAnalista);
        string[] caminhos = ["/bff", "/bff/", "/bff/outra", "/bff/sessao/extra", "/BFF/Outra"];

        foreach (var caminho in caminhos)
        {
            var semSessao = await AbrirAsync(caminho, sessao: null, 401);
            var semSessaoPost = await EnviarAsync(caminho, sessao: null, 401);

            foreach (var resultado in new[] { semSessao, semSessaoPost })
            {
                resultado.Context.Response.Headers.Location.ToString().ShouldBeEmpty(caminho);
                (await resultado.ReadAsTextAsync()).ShouldNotContain("ih-root", customMessage: caminho);
            }
            foreach (var sessao in new[] { admin, semHubAdmin })
            {
                // Não é rota do app: nada do index.html.
                foreach (var resultado in new[] { await AbrirAsync(caminho, sessao, 404), await EnviarAsync(caminho, sessao, 404) })
                    (await resultado.ReadAsTextAsync()).ShouldNotContain("ih-root", customMessage: caminho);
            }
        }
    }

    [Fact]
    public async Task DeveImpedirOEnquadramentoPorOutroSite_QuandoEntregarOAppOuOErro()
    {
        const string SoMesmoSite = "frame-ancestors 'self'";
        var sessao = SessaoTeste.Cookie(bff.Host, "admin.teste", SessaoTeste.PapeisAdmin);
        using var ngServe = new ApiFalsa(200, "<html>ng serve</html>", "text/html");
        await using var desenvolvimento = await BffTeste.IniciarAsync(infraestrutura,
            builder => builder.UseSetting("Spa:UrlDesenvolvimento", ngServe.Url));
        var sessaoDoDesenvolvimento = SessaoTeste.Cookie(desenvolvimento, "admin.teste", SessaoTeste.PapeisAdmin);

        // O index.html (pelas rotas do app ou pedido direto) e os arquivos do build, com hash e sem hash.
        var doBuild = new List<IScenarioResult>();
        foreach (var caminho in new[]
                 {
                     "/rest", "/usuarios/joao.silva", "/index.html", "/" + Infraestrutura.ArquivoComHash,
                     "/" + Infraestrutura.ChunkComHash, "/" + Infraestrutura.ArquivoSemHash, "/" + Infraestrutura.FonteSemHash,
                 })
            doBuild.Add(await AbrirAsync(caminho, sessao, 200));
        // No desenvolvimento, o que vem do ng serve.
        var doNgServe = new[]
        {
            await AbrirAsync(desenvolvimento, "/rest", sessaoDoDesenvolvimento, 200),
            await AbrirAsync(desenvolvimento, "/main.js", sessaoDoDesenvolvimento, 200),
        };
        // A página de erro aparece sem sessão.
        var erro = await AbrirAsync("/erro", sessao: null, 200);

        foreach (var resultado in doBuild.Concat(doNgServe).Append(erro))
        {
            var caminho = resultado.Context.Request.Path.ToString();
            resultado.Context.Response.Headers.ContentSecurityPolicy.ToString().ShouldBe(SoMesmoSite, caminho);
        }
        ngServe.Chamadas.Select(chamada => chamada.Path).ShouldBe(["/rest", "/main.js"]);
    }

    [Fact]
    public async Task DeveRepassarParaOServidorDeDesenvolvimento_QuandoHouverUrlDeDesenvolvimento()
    {
        // O WireMock fica no lugar do ng serve e da Api.
        using var ngServe = new ApiFalsa(200, "<html>ng serve</html>", "text/html");
        using var api = new ApiFalsa(200, "{}");
        await using var host = await BffTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseSetting("Spa:UrlDesenvolvimento", ngServe.Url);
            builder.UseSetting("Api:UrlBase", api.Url);
        });
        var sessao = SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin);

        // Sem sessão, nada chega ao ng serve.
        foreach (var caminho in new[] { "/rest", "/main.js" })
            new Uri((await AbrirAsync(host, caminho, sessao: null, 302)).Context.Response.Headers.Location.ToString())
                .GetLeftPart(UriPartial.Path).ShouldBe(infraestrutura.Keycloak.EnderecoDeAutorizacao, caminho);
        var rota = await AbrirAsync(host, "/rest", sessao, 200);
        var arquivo = await AbrirAsync(host, "/main.js", sessao, 200);
        var doVite = await AbrirAsync(host, "/@vite/client", sessao, 200);
        var sessaoDoApp = await AbrirAsync(host, "/bff/sessao", sessao, 200);
        var saude = await AbrirAsync(host, "/alive", sessao, 200);
        var repasse = await host.Scenario(cenario =>
        {
            cenario.Get.Url("/api/v1/status");
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.WithRequestHeader("X-CSRF", "1");
            cenario.StatusCodeShouldBe(200);
        });

        // As rotas e os arquivos do app vêm do ng serve, no lugar do build do wwwroot.
        foreach (var resultado in new[] { rota, arquivo, doVite })
            (await resultado.ReadAsTextAsync()).ShouldBe("<html>ng serve</html>");
        (await sessaoDoApp.ReadAsTextAsync()).ShouldContain("\"login\":\"admin.teste\"");
        (await saude.ReadAsTextAsync()).ShouldBe("Healthy");
        (await repasse.ReadAsTextAsync()).ShouldBe("{}");
        ngServe.Chamadas.Select(chamada => chamada.Path).ShouldBe(["/rest", "/main.js", "/@vite/client"]);
        api.Chamadas.Select(chamada => chamada.Path).ShouldBe(["/api/v1/status"]);
        // O cookie da sessão não sai do BFF.
        ngServe.Chamadas.ShouldAllBe(chamada => !chamada.Headers!.ContainsKey(HeaderNames.Cookie));
    }

    private Task<IScenarioResult> AbrirAsync(string caminho, string? sessao, int status) => AbrirAsync(bff.Host, caminho, sessao, status);

    private Task<IScenarioResult> EnviarAsync(string caminho, string? sessao, int status) =>
        bff.Host.Scenario(cenario =>
        {
            cenario.Post.Url(caminho);
            if (sessao is not null)
                cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.StatusCodeShouldBe(status);
        });

    private static Task<IScenarioResult> AbrirAsync(IAlbaHost host, string caminho, string? sessao, int status) =>
        host.Scenario(cenario =>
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
        bff.Host.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(OpenIdConnectDefaults.AuthenticationScheme);
}
