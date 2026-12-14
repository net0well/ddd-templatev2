using System.Text;
using System.Text.Json;
using Alba;
using IntegrationHub.Api.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using static IntegrationHub.IntegrationTests.Api.Salesforce.ConsultasSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.Salesforce;

// Lê as rotas do Salesforce que a Api mapeia de verdade: rota nova desses assuntos entra aqui sozinha, e a lista esperada
// diz qual papel cada uma exige.
public sealed class AcessoSalesforceTests(Infraestrutura infraestrutura)
{
    private static readonly string[] Assuntos = ["leads", "casos", "produtos", "contas", "contatos", "oportunidades"];

    private static readonly string[] Consultas =
    [
        "GET api/v{version:apiVersion}/leads",
        "GET api/v{version:apiVersion}/leads/{idCrm}",
        "GET api/v{version:apiVersion}/casos",
        "GET api/v{version:apiVersion}/casos/{idCrm}",
        "GET api/v{version:apiVersion}/produtos",
        "GET api/v{version:apiVersion}/produtos/{idCrm}",
        "GET api/v{version:apiVersion}/produtos/{idCrm}/precos",
    ];

    private static readonly string[] Atualizacoes =
    [
        "PATCH api/v{version:apiVersion}/contas/{idCrm}",
        "PATCH api/v{version:apiVersion}/contatos/{idCrm}",
        "PATCH api/v{version:apiVersion}/oportunidades/{idCrm}",
    ];

    [Fact]
    public async Task DeveDeclararHubAnalista_QuandoForUmaConsultaDoSalesforce()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var rotas = Rotas(host).Where(rota => rota.Metodo == "GET").ToList();

        rotas.Select(rota => $"{rota.Metodo} {rota.Padrao}").ShouldBe(Consultas, ignoreOrder: true);
        rotas.Select(rota => $"{rota.Metodo} {rota.Padrao}: {rota.Policies}")
            .ShouldBe(Consultas.Select(consulta => $"{consulta}: {Politicas.HubAnalista}"), ignoreOrder: true);
    }

    [Fact]
    public async Task DeveDeclararHubAdmin_QuandoForUmPatchDoSalesforce()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var rotas = Rotas(host).Where(rota => rota.Metodo != "GET").ToList();

        rotas.Select(rota => $"{rota.Metodo} {rota.Padrao}: {rota.Policies}")
            .ShouldBe(Atualizacoes.Select(atualizacao => $"{atualizacao}: {Politicas.HubAdmin}"), ignoreOrder: true);
    }

    [Fact]
    public async Task DeveResponder401SemChamarOSalesforce_QuandoNaoHouverTokenOuForInvalido()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);
        // Assinado por outra chave: a Api não aceita.
        var tokenInvalido = TokenTeste.Gerar(AutorId, ["hub.admin", "hub.analista"],
            chave: new SymmetricSecurityKey(Encoding.UTF8.GetBytes("outra-chave-que-a-api-nao-conhece-de-jeito-nenhum")));

        var resultados = new List<string>();
        foreach (var rota in Rotas(host))
        {
            resultados.Add(await StatusECodigoAsync(host, rota, token: null));
            resultados.Add(await StatusECodigoAsync(host, rota, tokenInvalido));
        }

        resultados.Count.ShouldBe((Consultas.Length + Atualizacoes.Length) * 2);
        resultados.ShouldAllBe(resultado => resultado.EndsWith(": 401 comum.nao_autenticado", StringComparison.Ordinal));
        salesforce.Chamadas().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder403SemChamarOSalesforce_QuandoUmUsuarioSemPapelConsultar()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);
        var semPapel = TokenTeste.Gerar(AutorId, []);

        var resultados = new List<string>();
        foreach (var rota in Rotas(host).Where(rota => rota.Metodo == "GET"))
            resultados.Add(await StatusECodigoAsync(host, rota, semPapel));

        resultados.Count.ShouldBe(Consultas.Length);
        resultados.ShouldAllBe(resultado => resultado.EndsWith(": 403 comum.acesso_negado", StringComparison.Ordinal));
        salesforce.Chamadas().ShouldBeEmpty();
        (await Usuarios.RegistrosAuditoriaTeste.LinhasAsync(host)).ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder403SemChamarNemGravar_QuandoUmAnalistaAtualizar()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultados = new List<string>();
        foreach (var rota in Rotas(host).Where(rota => rota.Metodo == "PATCH"))
            resultados.Add(await StatusECodigoAsync(host, rota, TokenAnalista()));

        resultados.Count.ShouldBe(Atualizacoes.Length);
        resultados.ShouldAllBe(resultado => resultado.EndsWith(": 403 comum.acesso_negado", StringComparison.Ordinal));
        salesforce.Chamadas().ShouldBeEmpty();
        (await Usuarios.RegistrosAuditoriaTeste.LinhasAsync(host)).ShouldBeEmpty();
    }

    private static List<Rota> Rotas(IAlbaHost host) =>
        host.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(rota => Assuntos.Any(assunto =>
                rota.RoutePattern.RawText?.TrimStart('/').StartsWith($"api/v{{version:apiVersion}}/{assunto}", StringComparison.Ordinal) == true))
            .SelectMany(rota => (rota.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["GET"])
                .Select(metodo => new Rota(
                    metodo,
                    rota.RoutePattern.RawText!.TrimStart('/'),
                    string.Join(", ", rota.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(autorizacao => autorizacao.Policy).OfType<string>()))))
            .ToList();

    private static async Task<string> StatusECodigoAsync(IAlbaHost host, Rota rota, string? token)
    {
        var url = "/" + rota.Padrao.Replace("{version:apiVersion}", "1").Replace("{idCrm}", IdLead);
        var resultado = await host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            cenario.ConfigureHttpContext(contexto => contexto.Request.Method = rota.Metodo);
            if (token is not null)
                cenario.WithBearerToken(token);
            cenario.IgnoreStatusCode();
        });
        var problema = await resultado.ReadAsJsonAsync<JsonElement>();

        return $"{rota.Metodo} {url}: {resultado.Context.Response.StatusCode} {problema.GetProperty("codigo").GetString()}";
    }

    private sealed record Rota(string Metodo, string Padrao, string Policies);
}
