using System.Text.Json;
using Alba;
using IntegrationHub.Bff.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Bff.Tests.Sessao;

// O app lê os dados da sessão por aqui, com o cookie de teste; nenhum token sai do BFF.
public sealed class SessaoEndpointsTests(Infraestrutura infraestrutura)
{
    private const string Caminho = "/bff/sessao";

    [Fact]
    public async Task DeveDevolverLoginPapeisAmbienteEIntervalo_QuandoHouverSessao()
    {
        // Fora do Development, com o Keycloak e a Api em https; a sessão já aberta não chama o Keycloak.
        await using var host = await BffTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Autenticacao:Authority", "https://keycloak.exemplo.com/realms/integrationhub");
            builder.UseSetting("Api:UrlBase", "https://api.exemplo.com");
            builder.UseSetting("Status:IntervaloDeAtualizacao", "00:01:30");
        });

        var resposta = await PedirAsync(host, SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin), 200);
        using var json = JsonDocument.Parse(await resposta.ReadAsTextAsync());
        var sessao = json.RootElement;

        resposta.Context.Response.ContentType.ShouldNotBeNull().ShouldStartWith("application/json");
        sessao.EnumerateObject().Select(campo => campo.Name)
            .ShouldBe(["login", "papeis", "ambiente", "intervaloDeAtualizacaoSegundos", "tokenAntiforgery", "links"]);
        sessao.GetProperty("login").GetString().ShouldBe("admin.teste");
        sessao.GetProperty("papeis").EnumerateArray().Select(papel => papel.GetString()).ShouldBe(["hub.admin", "hub.analista"]);
        sessao.GetProperty("ambiente").GetString().ShouldBe("Production");
        sessao.GetProperty("intervaloDeAtualizacaoSegundos").GetInt32().ShouldBe(90);
    }

    [Fact]
    public async Task DeveDevolverOTokenAntiforgeryDoLogout_QuandoHouverSessao()
    {
        await using var host = await BffTeste.IniciarAsync(infraestrutura);
        var sessao = SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin);

        var resposta = await PedirAsync(host, sessao, 200);
        using var json = JsonDocument.Parse(await resposta.ReadAsTextAsync());
        var token = json.RootElement.GetProperty("tokenAntiforgery").GetString();
        var cookie = SetCookieHeaderValue.ParseList(resposta.Context.Response.Headers.SetCookie)
            .Where(item => item.Name.ToString().StartsWith(".AspNetCore.Antiforgery.", StringComparison.Ordinal))
            .ShouldHaveSingleItem();

        token.ShouldNotBeNullOrWhiteSpace();
        // O token do formulário só vale com o cookie que o acompanha, que o JavaScript do app não lê.
        token.ShouldNotBe(cookie.Value.ToString());
        cookie.HttpOnly.ShouldBeTrue();
        cookie.SameSite.ShouldBe(Microsoft.Net.Http.Headers.SameSiteMode.Strict);
        // O mesmo token encerra a sessão pelo formulário do logout.
        var saida = await host.Scenario(cenario =>
        {
            cenario.Post.FormData(new Dictionary<string, string> { ["__RequestVerificationToken"] = token! }).ToUrl("/authentication/logout");
            cenario.WithRequestHeader(HeaderNames.Cookie, $"{sessao}; {cookie.Name}={cookie.Value}");
            cenario.StatusCodeShouldBe(302);
        });
        new Uri(saida.Context.Response.Headers.Location.ToString()).GetLeftPart(UriPartial.Path).ShouldBe(infraestrutura.Keycloak.EnderecoDeLogout);
    }

    [Fact]
    public async Task DeveDevolverOsLinksSoParaHubAdmin_QuandoPedirASessao()
    {
        // O Development já traz o Painel do Aspire como primeiro link.
        await using var host = await BffTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseSetting("Observabilidade:Links:1:Nome", "Grafana");
            builder.UseSetting("Observabilidade:Links:1:Url", "https://grafana.exemplo.com");
        });

        var doAdmin = await LinksAsync(host, SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin));
        var semHubAdmin = await LinksAsync(host, SessaoTeste.Cookie(host, "consulta.teste", SessaoTeste.PapeisAnalista));

        doAdmin.ShouldBe([("Painel do Aspire", "https://localhost:17044"), ("Grafana", "https://grafana.exemplo.com")]);
        // Sem o papel, só o nome: o menu mostra o link desabilitado e sem endereço.
        semHubAdmin.ShouldBe([("Painel do Aspire", null), ("Grafana", null)]);
    }

    [Fact]
    public async Task DeveResponder401SemRedirecionar_QuandoNaoHouverSessao()
    {
        await using var host = await BffTeste.IniciarAsync(infraestrutura);

        var semSessao = await PedirAsync(host, cookie: null, 401);
        var comBarraNoFim = await host.Scenario(cenario =>
        {
            cenario.Get.Url(Caminho + "/");
            cenario.StatusCodeShouldBe(401);
        });

        foreach (var resultado in new[] { semSessao, comBarraNoFim })
        {
            resultado.Context.Response.Headers.Location.ToString().ShouldBeEmpty();
            (await resultado.ReadAsTextAsync()).ShouldBeEmpty();
        }
        // A regra é do próprio endpoint, não só da FallbackPolicy.
        var endpoint = semSessao.Context.GetEndpoint().ShouldNotBeNull();
        endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(autorizacao => autorizacao.Policy).ShouldContain(Politicas.SessaoApi);
        endpoint.Metadata.GetMetadata<IAllowAnonymous>().ShouldBeNull();
    }

    [Fact]
    public async Task DeveNaoTrazerTokenNemLinkDoAspire_QuandoOUsuarioNaoForHubAdmin()
    {
        // Como no AppHost: o link do painel leva o token de login dele.
        const string TokenDoPainel = "token-de-login-do-painel";
        await using var host = await BffTeste.IniciarAsync(infraestrutura, builder =>
            builder.UseSetting("Observabilidade:Links:0:Url", "https://localhost:17044/login?t=" + TokenDoPainel));

        var semHubAdmin = await PedirAsync(host, SessaoTeste.Cookie(host, "consulta.teste", SessaoTeste.PapeisAnalista), 200);
        var doAdmin = await PedirAsync(host, SessaoTeste.Cookie(host, "admin.teste", SessaoTeste.PapeisAdmin), 200);

        var respostaSemHubAdmin = await TudoAsync(semHubAdmin);
        foreach (var proibido in new[] { SessaoTeste.AccessToken, SessaoTeste.RefreshToken, SessaoTeste.IdToken, TokenDoPainel, "17044", "localhost" })
            respostaSemHubAdmin.ShouldNotContain(proibido);
        // Vai só o nome do link, sem endereço.
        using (var json = JsonDocument.Parse(await semHubAdmin.ReadAsTextAsync()))
        {
            var link = json.RootElement.GetProperty("links").EnumerateArray().ShouldHaveSingleItem();
            link.GetProperty("nome").GetString().ShouldBe("Painel do Aspire");
            link.GetProperty("url").ValueKind.ShouldBe(JsonValueKind.Null);
        }
        // Para o admin vai o link, mas nenhum token da sessão.
        var respostaDoAdmin = await TudoAsync(doAdmin);
        respostaDoAdmin.ShouldContain(TokenDoPainel);
        foreach (var token in new[] { SessaoTeste.AccessToken, SessaoTeste.RefreshToken, SessaoTeste.IdToken })
            respostaDoAdmin.ShouldNotContain(token);
    }

    private static Task<IScenarioResult> PedirAsync(IAlbaHost host, string? cookie, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Get.Url(Caminho);
            if (cookie is not null)
                cenario.WithRequestHeader(HeaderNames.Cookie, cookie);
            cenario.StatusCodeShouldBe(status);
        });

    private static async Task<List<(string? Nome, string? Url)>> LinksAsync(IAlbaHost host, string cookie)
    {
        using var json = JsonDocument.Parse(await (await PedirAsync(host, cookie, 200)).ReadAsTextAsync());

        return json.RootElement.GetProperty("links").EnumerateArray()
            .Select(link => (link.GetProperty("nome").GetString(), link.GetProperty("url").GetString()))
            .ToList();
    }

    // Corpo e cabeçalhos da resposta, como o navegador recebe.
    private static async Task<string> TudoAsync(IScenarioResult resultado) =>
        string.Join('\n', resultado.Context.Response.Headers.SelectMany(cabecalho => cabecalho.Value.Select(valor => $"{cabecalho.Key}: {valor}")))
        + '\n' + await resultado.ReadAsTextAsync();
}
