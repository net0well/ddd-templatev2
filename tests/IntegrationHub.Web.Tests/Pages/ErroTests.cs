using System.Net;
using System.Net.Sockets;
using Alba;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Hosting;

namespace IntegrationHub.Web.Tests.Pages;

// Keycloak fora do ar: o endereço dele é https numa porta em que ninguém escuta, e o login (o desafio da página sem
// sessão) falha ao ler o discovery. A Api fica em https, como fora do Development.
public sealed class ErroTests(Infraestrutura infraestrutura)
{
    private const string TraceDaRequisicao = "4bf92f3577b34da6a3ce929d0e0e4736";

    [Fact]
    public async Task DeveMostrarAPaginaDeErroComTraceId_QuandoOKeycloakEstiverFora()
    {
        await using var host = await IniciarComOKeycloakForaAsync("Production");

        var alive = await host.Scenario(cenario =>
        {
            cenario.Get.Url("/alive");
            cenario.StatusCodeShouldBe(200);
        });
        // O navegador (ou um proxy) manda o trace W3C; o código de rastreio é o da requisição dentro desse trace.
        var login = await host.Scenario(cenario =>
        {
            cenario.Get.Url("/rest");
            cenario.WithRequestHeader("traceparent", $"00-{TraceDaRequisicao}-00f067aa0ba902b7-01");
            cenario.StatusCodeShouldBe(500);
        });
        var pagina = await LerAsync(login);

        (await alive.ReadAsTextAsync()).ShouldBe("Healthy");
        pagina.QuerySelector("h1").ShouldNotBeNull().TextContent.ShouldBe("Não foi possível concluir a operação");
        Texto(pagina.QuerySelector(".painel-aviso p")!).ShouldBe("Não foi possível concluir a operação. Tente de novo em alguns minutos.");
        Texto(pagina.QuerySelector(".painel-aviso p.secundario")!).ShouldMatch($"^Código de rastreio: 00-{TraceDaRequisicao}-[0-9a-f]{{16}}-0[01]$");
        pagina.QuerySelector(".painel-aviso a").ShouldNotBeNull().GetAttribute("href").ShouldBe("/rest");
        Texto(pagina.QuerySelector(".painel-aviso a")!).ShouldBe("Voltar para o status");
        // Página estática: sem menu, sem usuário e sem circuito.
        pagina.QuerySelector(".menu").ShouldBeNull();
        pagina.QuerySelector(".usuario").ShouldBeNull();
        pagina.Body.ShouldNotBeNull().InnerHtml.ShouldNotContain("\"type\":\"server\"");
    }

    [Fact]
    public async Task DeveNaoMostrarPilha_QuandoOcorrerErroForaDoDevelopment()
    {
        await using var host = await IniciarComOKeycloakForaAsync("Production");

        var login = await host.Scenario(cenario =>
        {
            cenario.Get.Url("/authentication/login?returnUrl=%2Frest");
            cenario.StatusCodeShouldBe(500);
        });
        var html = WebUtility.HtmlDecode(await login.ReadAsTextAsync());

        html.ShouldContain("Não foi possível concluir a operação. Tente de novo em alguns minutos.");
        html.ShouldNotContain("Exception");
        html.ShouldNotContain("IDX");
        html.ShouldNotContain("Unable to obtain configuration");
        html.ShouldNotContain("Microsoft.IdentityModel");
        html.ShouldNotContain(" at ");
        html.ShouldNotContain("keycloak.");
        html.ShouldNotContain("/realms/integrationhub");
    }

    private Task<IAlbaHost> IniciarComOKeycloakForaAsync(string ambiente) =>
        WebTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseEnvironment(ambiente);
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
