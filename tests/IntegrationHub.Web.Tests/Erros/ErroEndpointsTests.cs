using System.Net;
using System.Net.Sockets;
using Alba;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Web.Tests.Erros;

// Keycloak fora do ar: o endereço dele é https numa porta em que ninguém escuta, e a operação que precisa dele (o login,
// o desafio da rota sem sessão, a saída) falha ao ler o discovery. A Api fica em https, como fora do Development.
public sealed class ErroEndpointsTests(Infraestrutura infraestrutura)
{
    private const string TraceDaRequisicao = "4bf92f3577b34da6a3ce929d0e0e4736";

    [Fact]
    public async Task DeveMostrarAPaginaDeErroComOCodigoDeRastreio_QuandoOLoginFalharForaDoDevelopment()
    {
        await using var host = await IniciarComOKeycloakForaAsync();
        var sessao = SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.SoHubAdmin);

        var alive = await host.Scenario(cenario =>
        {
            cenario.Get.Url("/alive");
            cenario.StatusCodeShouldBe(200);
        });
        // O navegador (ou um proxy) manda o trace W3C; o código de rastreio é o da requisição dentro desse trace.
        var login = await host.Scenario(cenario =>
        {
            cenario.Get.Url("/authentication/login?returnUrl=%2Frest");
            cenario.WithRequestHeader("traceparent", $"00-{TraceDaRequisicao}-00f067aa0ba902b7-01");
            cenario.StatusCodeShouldBe(500);
        });
        var rotaSemSessao = await host.Scenario(cenario =>
        {
            cenario.Get.Url("/rest");
            cenario.WithRequestHeader("traceparent", $"00-{TraceDaRequisicao}-00f067aa0ba902b7-01");
            cenario.StatusCodeShouldBe(500);
        });
        var antiforgery = await SessaoTeste.AntiforgeryAsync(host, sessao);
        var saida = await host.Scenario(cenario =>
        {
            cenario.Post.FormData(new Dictionary<string, string> { ["__RequestVerificationToken"] = antiforgery.Token }).ToUrl("/authentication/logout");
            cenario.WithRequestHeader(HeaderNames.Cookie, $"{sessao}; {antiforgery.Cookie}");
            cenario.WithRequestHeader("traceparent", $"00-{TraceDaRequisicao}-00f067aa0ba902b7-01");
            cenario.StatusCodeShouldBe(500);
        });

        (await alive.ReadAsTextAsync()).ShouldBe("Healthy");
        foreach (var resultado in new[] { login, rotaSemSessao, saida })
        {
            var caminho = resultado.Context.Request.Path.ToString();
            resultado.Context.Response.ContentType.ShouldNotBeNull().ShouldStartWith("text/html", customMessage: caminho);
            var html = await resultado.ReadAsTextAsync();
            var pagina = await new HtmlParser().ParseDocumentAsync(html);

            pagina.QuerySelector("h1").ShouldNotBeNull(caminho).TextContent.ShouldBe("Não foi possível concluir a operação", caminho);
            Texto(pagina.QuerySelector(".painel-aviso p")!).ShouldBe("Não foi possível concluir a operação. Tente de novo em alguns minutos.", caminho);
            Texto(pagina.QuerySelector(".painel-aviso p.secundario")!)
                .ShouldMatch($"^Código de rastreio: 00-{TraceDaRequisicao}-[0-9a-f]{{16}}-0[01]$", caminho);
            pagina.QuerySelector(".painel-aviso a").ShouldNotBeNull(caminho).GetAttribute("href").ShouldBe("/rest", caminho);
            Texto(pagina.QuerySelector(".painel-aviso a")!).ShouldBe("Voltar para o status", caminho);
            // Barra superior com o selo do ambiente do Web; sem menu e sem usuário.
            Texto(pagina.QuerySelector(".barra .marca")!).ShouldBe("IntegrationHub", caminho);
            Texto(pagina.QuerySelector(".barra .marca-sub")!).ShouldBe("Administração", caminho);
            var selo = pagina.QuerySelector(".barra .ambiente").ShouldNotBeNull(caminho);
            Texto(selo).ShouldBe("Produção", caminho);
            selo.ClassList.ShouldContain("ambiente-prd", caminho);
            pagina.QuerySelector(".menu").ShouldBeNull(caminho);
            pagina.QuerySelector(".usuario").ShouldBeNull(caminho);
            // Sem pilha nem mensagem interna.
            var texto = WebUtility.HtmlDecode(html);
            foreach (var interno in new[] { "Exception", "IDX", "Unable to obtain configuration", "Microsoft.IdentityModel", " at ", "keycloak.", "/realms/integrationhub" })
                texto.ShouldNotContain(interno, customMessage: caminho);
        }
    }

    [Fact]
    public async Task DeveAbrirSemSessaoEComOEstiloNaPropriaPagina_QuandoPedirAPaginaDeErro()
    {
        await using var host = await WebTeste.IniciarAsync(infraestrutura);

        var resultado = await host.Scenario(cenario =>
        {
            cenario.Get.Url("/erro");
            cenario.StatusCodeShouldBe(200);
        });
        var pagina = await LerAsync(resultado);

        pagina.QuerySelector("h1").ShouldNotBeNull().TextContent.ShouldBe("Não foi possível concluir a operação");
        var selo = pagina.QuerySelector(".barra .ambiente").ShouldNotBeNull();
        Texto(selo).ShouldBe("Desenvolvimento");
        selo.ClassList.ShouldContain("ambiente-dev");
        // Os arquivos do Web exigem sessão: o CSS e os ícones vêm dentro do HTML.
        pagina.QuerySelectorAll("style").ShouldNotBeEmpty();
        pagina.QuerySelectorAll("link[href], script[src], img[src]").ShouldBeEmpty();
        pagina.QuerySelectorAll(".painel-aviso svg").Length.ShouldBe(2);
        // A regra é do próprio endpoint: anônimo.
        var endpoints = host.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText?.Trim('/') == "erro")
            .ToList();
        endpoints.ShouldNotBeEmpty();
        endpoints.ShouldAllBe(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() != null);
    }

    private Task<IAlbaHost> IniciarComOKeycloakForaAsync() =>
        WebTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Autenticacao:Authority", $"https://localhost:{PortaFechada()}/realms/integrationhub");
            builder.UseSetting("Api:UrlBase", "https://api.exemplo.com");
        });

    private static async Task<IHtmlDocument> LerAsync(IScenarioResult resultado) =>
        await new HtmlParser().ParseDocumentAsync(await resultado.ReadAsTextAsync());

    private static string Texto(IElement elemento) =>
        string.Join(' ', elemento.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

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
