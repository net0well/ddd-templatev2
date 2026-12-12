using System.Net;
using Alba;
using IntegrationHub.Bff.Authentication;
using IntegrationHub.Bff.Tests.Swagger;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Bff.Tests.Authentication;

// Lê as rotas que o BFF mapeia de verdade: cada uma declara a policy ou a própria regra; nenhuma fica só com a
// FallbackPolicy.
public sealed class RotasTests(Infraestrutura infraestrutura)
{
    private const string Anonima = "anônima";
    private const string Sessao = "sessão";
    private const string QualquerMetodo = "*";

    private static readonly string[] PoliciesDePapel = [Politicas.HubAdmin, Politicas.HubAdminApi, Politicas.HubAnalistaApi];

    // Valor de cada parâmetro de rota: a versão do Swagger, um caminho da Api e a tela do Swagger.
    private static readonly Dictionary<string, string> ValoresExemplo = new()
    {
        ["versao"] = "v1",
        ["caminho"] = "v1/status",
        ["path"] = "index.html",
    };

    [Fact]
    public async Task DeveDeclararARegraDeAcesso_QuandoListarAsRotasDoBff()
    {
        using var api = new ApiFalsa(200, "{}");
        await using var host = await BffTeste.IniciarAsync(infraestrutura, builder => builder.UseSetting("Api:UrlBase", api.Url));

        var rotas = Rotas(host).Select(rota => $"{rota.Metodo} {rota.Padrao}: {rota.Regra}");

        rotas.ShouldBe(
        [
            $"GET /: {Anonima}",
            $"GET /authentication/login: {Anonima}",
            $"POST /authentication/logout: {Anonima}",
            $"GET /bff/sessao: {Politicas.SessaoApi}",
            $"{QualquerMetodo} /erro: {Anonima}",
            $"{QualquerMetodo} /bff/{{**resto}}: {Politicas.SessaoApi}",
            $"{QualquerMetodo} /alive: {Anonima}",
            $"{QualquerMetodo} /swagger/{{versao}}/swagger.json: {Politicas.HubAdminApi}",
            $"{QualquerMetodo} /api/{{**caminho}}: {Politicas.HubAnalistaApi}",
            $"{QualquerMetodo} /swagger/{{**path}}: {Politicas.HubAdmin}",
            $"GET /{{*caminho:rotaapp}}: {Sessao}",
            $"HEAD /{{*caminho:rotaapp}}: {Sessao}",
        ], ignoreOrder: true);
    }

    [Fact]
    public async Task DeveRecusarSemSessaoESemPapel_QuandoChamarCadaRotaComPapel()
    {
        using var api = new ApiFalsa(200, "{}");
        await using var host = await BffTeste.IniciarAsync(infraestrutura, builder => builder.UseSetting("Api:UrlBase", api.Url));
        using var cliente = host.Server.CreateClient();

        var resultados = new List<string>();
        foreach (var rota in Rotas(host).Where(rota => PoliciesDePapel.Contains(rota.Regra)))
        {
            // Sem o papel: o analista nas rotas de hub.admin; no repasse da Api, quem não tem papel do hub.
            var papeis = rota.Regra == Politicas.HubAnalistaApi ? SessaoTeste.SemPapelHub : SessaoTeste.PapeisAnalista;
            using var semSessao = await EnviarAsync(cliente, rota, cookie: null);
            using var semOPapel = await EnviarAsync(cliente, rota, SessaoTeste.Cookie(host, "usuario.teste", papeis));
            resultados.Add($"{rota.Metodo} {rota.Url} ({rota.Regra}): {Resposta(semSessao)} e {Resposta(semOPapel)}");
        }

        resultados.ShouldBe(
        [
            $"{QualquerMetodo} /swagger/v1/swagger.json ({Politicas.HubAdminApi}): 401 e 403",
            $"{QualquerMetodo} /api/v1/status ({Politicas.HubAnalistaApi}): 401 e 403",
            $"{QualquerMetodo} /swagger/index.html ({Politicas.HubAdmin}): login e acesso negado",
        ], ignoreOrder: true);
        api.Chamadas.ShouldBeEmpty();
    }

    private static List<Rota> Rotas(IAlbaHost host) =>
        host.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .SelectMany(rota => (rota.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [QualquerMetodo])
                .Select(metodo => new Rota(metodo, "/" + rota.RoutePattern.RawText?.TrimStart('/'), Url(rota.RoutePattern), Regra(rota))))
            .ToList();

    // A policy que a rota declara, "anônima" quando ela libera o acesso, "sessão" quando exige só o usuário autenticado
    // (a política padrão) e "sem regra" quando só a FallbackPolicy valeria.
    private static string Regra(RouteEndpoint rota)
    {
        if (rota.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            return Anonima;

        var autorizacoes = rota.Metadata.GetOrderedMetadata<IAuthorizeData>();
        if (autorizacoes.Count == 0)
            return "sem regra";

        var policies = autorizacoes.Select(autorizacao => autorizacao.Policy).OfType<string>().ToList();
        return policies.Count == 0 ? Sessao : string.Join(", ", policies);
    }

    private static string Url(RoutePattern padrao) =>
        "/" + string.Join('/', padrao.PathSegments.Select(segmento => string.Concat(segmento.Parts.Select(parte => parte switch
        {
            RoutePatternLiteralPart literal => literal.Content,
            RoutePatternSeparatorPart separador => separador.Content,
            RoutePatternParameterPart parametro => ValoresExemplo.GetValueOrDefault(parametro.Name, parametro.Name),
            _ => string.Empty
        }))));

    // Página: o destino do redirecionamento; chamada da Api: o status.
    private string Resposta(HttpResponseMessage resposta) =>
        resposta.StatusCode == HttpStatusCode.Redirect
            ? resposta.Headers.Location?.GetLeftPart(UriPartial.Path) == infraestrutura.Keycloak.EnderecoDeAutorizacao ? "login"
            : resposta.Headers.Location?.AbsolutePath == "/acesso-negado" ? "acesso negado"
            : $"302 para {resposta.Headers.Location}"
            : $"{(int)resposta.StatusCode}";

    // Com o X-CSRF que o app põe: a recusa vem da sessão ou do papel, não do cabeçalho.
    private static Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, Rota rota, string? cookie)
    {
        var requisicao = new HttpRequestMessage(new HttpMethod(rota.Metodo == QualquerMetodo ? "GET" : rota.Metodo), rota.Url);
        requisicao.Headers.Add("X-CSRF", "1");
        if (cookie is not null)
            requisicao.Headers.Add(HeaderNames.Cookie, cookie);

        return cliente.SendAsync(requisicao, TestContext.Current.CancellationToken);
    }

    private sealed record Rota(string Metodo, string Padrao, string Url, string Regra);
}
