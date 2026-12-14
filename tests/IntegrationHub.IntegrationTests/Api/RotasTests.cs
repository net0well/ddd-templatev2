using Alba;
using IntegrationHub.Api.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.IntegrationTests.Api;

// Lê as rotas que a Api mapeia de verdade (sem as rotas só de teste): toda rota nova entra nestes testes sozinha.
public sealed class RotasTests(AppTeste app, Infraestrutura infraestrutura) : IClassFixture<AppTeste>
{
    private const string Anonima = "anônima";
    private const string IdExemplo = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";

    private static readonly string[] PoliciesDosPapeis = [Politicas.HubAnalista, Politicas.HubAdmin];

    // Valor de cada parâmetro de rota que não é id: a versão da Api e o documento do Swagger.
    private static readonly Dictionary<string, string> ValoresExemplo = new()
    {
        ["version"] = "1",
        ["documentName"] = "v1",
        ["extension"] = "json",
    };

    [Fact]
    public async Task DeveDeclararOPapelOuOAcessoAnonimo_QuandoListarAsRotasDaApi()
    {
        await using var producao = await AppTeste.IniciarAsync(infraestrutura, builder => builder.UseEnvironment("Production"));

        var noDesenvolvimento = Rotas(app.Host);
        var naProducao = Rotas(producao);

        noDesenvolvimento.Where(rota => !PoliciesDosPapeis.Contains(rota.Regra)).Select(Descricao).ShouldBe(
        [
            $"GET /alive: {Anonima}",
            $"GET /health: {Anonima}",
            $"GET /swagger/{{documentName}}/swagger.{{extension}}: {Anonima}",
            $"HEAD /swagger/{{documentName}}/swagger.{{extension}}: {Anonima}",
            $"GET /swagger/{{**path}}: {Anonima}",
        ], ignoreOrder: true);
        naProducao.Where(rota => !PoliciesDosPapeis.Contains(rota.Regra)).Select(Descricao).ShouldBe(
        [
            $"GET /alive: {Anonima}",
            $"GET /health: {Anonima}",
        ], ignoreOrder: true);
        noDesenvolvimento.Select(Descricao).ShouldContain($"GET /api/v{{version:apiVersion}}/status: {Politicas.HubAnalista}");
        naProducao.Select(Descricao).ShouldContain($"GET /api/v{{version:apiVersion}}/status: {Politicas.HubAnalista}");
        naProducao.Select(Descricao).ShouldContain($"GET /swagger/{{documentName}}/swagger.{{extension}}: {Politicas.HubAdmin}");
    }

    [Fact]
    public async Task DeveResponder401SemTokenE403SemOPapel_QuandoChamarCadaRotaDaApi()
    {
        await using var producao = await AppTeste.IniciarAsync(infraestrutura, builder => builder.UseEnvironment("Production"));

        var resultados = new List<string>();
        foreach (var host in new[] { app.Host, producao })
        {
            foreach (var rota in Rotas(host).Where(rota => rota.Regra != Anonima))
            {
                // Sem o papel exigido: o analista nas rotas de hub.admin; nas outras, um token sem papel.
                string[] papeis = rota.Regra == Politicas.HubAdmin ? [Politicas.HubAnalista] : [];
                var semToken = await ChamarAsync(host, rota, token: null);
                var semOPapel = await ChamarAsync(host, rota, TokenTeste.Gerar("usuario-1", papeis));
                resultados.Add($"{rota.Metodo} {rota.Url}: {semToken} e {semOPapel}");
            }
        }

        resultados.ShouldContain("GET /api/v1/status: 401 e 403");
        resultados.ShouldContain("GET /swagger/v1/swagger.json: 401 e 403");
        resultados.ShouldAllBe(resultado => resultado.EndsWith(": 401 e 403", StringComparison.Ordinal));
    }

    private static List<Rota> Rotas(IAlbaHost host) =>
        host.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(rota => rota.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerTypeInfo.Assembly != typeof(RotasTests).Assembly)
            .SelectMany(rota => (rota.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["GET"])
                .Select(metodo => new Rota(metodo, "/" + rota.RoutePattern.RawText?.TrimStart('/'), Url(rota.RoutePattern), Regra(rota))))
            .ToList();

    // A policy de papel que a rota declara, "anônima" quando ela libera o acesso, ou o que sobrar (sem declaração).
    private static string Regra(RouteEndpoint rota)
    {
        if (rota.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            return Anonima;

        var policies = rota.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(autorizacao => autorizacao.Policy).OfType<string>().ToList();
        return policies.Count == 0 ? "sem policy" : string.Join(", ", policies);
    }

    private static string Url(RoutePattern padrao) =>
        "/" + string.Join('/', padrao.PathSegments.Select(segmento => string.Concat(segmento.Parts.Select(parte => parte switch
        {
            RoutePatternLiteralPart literal => literal.Content,
            RoutePatternSeparatorPart separador => separador.Content,
            RoutePatternParameterPart parametro => ValoresExemplo.GetValueOrDefault(parametro.Name, IdExemplo),
            _ => string.Empty
        }))));

    private static string Descricao(Rota rota) => $"{rota.Metodo} {rota.Padrao}: {rota.Regra}";

    private static async Task<int> ChamarAsync(IAlbaHost host, Rota rota, string? token)
    {
        var resultado = await host.Scenario(cenario =>
        {
            cenario.Get.Url(rota.Url);
            cenario.ConfigureHttpContext(contexto => contexto.Request.Method = rota.Metodo);
            if (token is not null)
                cenario.WithBearerToken(token);
            cenario.IgnoreStatusCode();
        });

        return resultado.Context.Response.StatusCode;
    }

    private sealed record Rota(string Metodo, string Padrao, string Url, string Regra);
}
