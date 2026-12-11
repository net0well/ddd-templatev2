using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Alba;
using IntegrationHub.Api.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class AutorizacaoTests(AppTeste app, Infraestrutura infraestrutura) : IClassFixture<AppTeste>
{
    private static readonly string[] RotasQuePodemSerAnonimas = ["/alive", "/health", "/swagger/v1/swagger.json", "/swagger/index.html"];

    [Fact]
    public async Task DeveResponder401NaoAutenticado_QuandoNaoHouverToken()
    {
        var resultado = await app.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/teste/politicas/hub-admin");
            cenario.StatusCodeShouldBe(401);
            cenario.Header("WWW-Authenticate").SingleValueShouldEqual("Bearer");
        });

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        resultado.Context.Response.ContentType.ShouldNotBeNull().ShouldStartWith("application/problem+json");
        problema.GetProperty("codigo").GetString().ShouldBe("comum.nao_autenticado");
        problema.GetProperty("title").GetString().ShouldBe("Não autenticado");
        problema.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task DeveResponder403AcessoNegado_QuandoFaltarOPapel()
    {
        var semOPapel = await app.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/teste/politicas/hub-admin");
            cenario.WithBearerToken(TokenTeste.Gerar("consulta.teste", ["hub.analista"]));
            cenario.StatusCodeShouldBe(403);
        });
        await app.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/teste/politicas/hub-admin");
            cenario.WithBearerToken(TokenTeste.Gerar("admin.teste", ["hub.admin", "hub.analista"]));
            cenario.StatusCodeShouldBe(204);
        });

        var problema = await semOPapel.ReadAsJsonAsync<JsonElement>();
        semOPapel.Context.Response.ContentType.ShouldNotBeNull().ShouldStartWith("application/problem+json");
        problema.GetProperty("codigo").GetString().ShouldBe("comum.acesso_negado");
        problema.GetProperty("title").GetString().ShouldBe("Acesso negado");
        problema.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task DeveTerSoAsPoliciesHubAnalistaEHubAdmin_QuandoLerAsPoliciesDaApi()
    {
        var opcoes = app.Host.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value;
        var autorizacao = app.Host.Services.GetRequiredService<IAuthorizationService>();
        var nomes = typeof(Politicas).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(campo => campo.IsLiteral)
            .Select(campo => (string)campo.GetRawConstantValue()!)
            .ToList();

        var papeisExigidos = nomes.Select(nome => opcoes.GetPolicy(nome).ShouldNotBeNull().Requirements
                .ShouldHaveSingleItem().ShouldBeOfType<RolesAuthorizationRequirement>().AllowedRoles.ToList())
            .ToList();
        var resultados = new List<(string Politica, bool SoAnalista, bool SoAdmin, bool Admin)>();
        foreach (var politica in nomes)
        {
            var soAnalista = await autorizacao.AuthorizeAsync(Usuario(["hub.analista"]), politica);
            var soAdmin = await autorizacao.AuthorizeAsync(Usuario(["hub.admin"]), politica);
            var admin = await autorizacao.AuthorizeAsync(Usuario(["hub.admin", "hub.analista"]), politica);
            resultados.Add((politica, soAnalista.Succeeded, soAdmin.Succeeded, admin.Succeeded));
        }

        nomes.ShouldBe(["hub.analista", "hub.admin"]);
        papeisExigidos.ShouldBe([["hub.analista"], ["hub.admin"]]);
        resultados.ShouldBe(
        [
            (Politicas.HubAnalista, true, false, true),
            (Politicas.HubAdmin, false, true, true)
        ]);
    }

    [Fact]
    public async Task DeveDeixarAnonimosSoHealthESwaggerDoDev_QuandoNaoHouverToken()
    {
        var semToken = await app.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/teste/sem-politica");
            cenario.StatusCodeShouldBe(401);
        });
        await app.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/teste/sem-politica");
            cenario.WithBearerToken(TokenTeste.Gerar("usuario-1", []));
            cenario.StatusCodeShouldBe(204);
        });

        await using var homologacao = await AppTeste.IniciarAsync(infraestrutura, builder => builder.UseEnvironment("Staging"));
        await using var producao = await AppTeste.IniciarAsync(infraestrutura, builder => builder.UseEnvironment("Production"));

        var noDesenvolvimento = await StatusSemTokenAsync(app.Host);
        var naHomologacao = await StatusSemTokenAsync(homologacao);
        var naProducao = await StatusSemTokenAsync(producao);

        var problema = await semToken.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("comum.nao_autenticado");
        noDesenvolvimento.ShouldBe([200, 200, 200, 200]);
        naHomologacao.ShouldBe([200, 200, 401, 401]);
        naProducao.ShouldBe([200, 200, 401, 401]);
    }

    private static async Task<List<int>> StatusSemTokenAsync(IAlbaHost host)
    {
        var status = new List<int>();
        foreach (var rota in RotasQuePodemSerAnonimas)
        {
            var resultado = await host.Scenario(cenario =>
            {
                cenario.Get.Url(rota);
                cenario.IgnoreStatusCode();
            });
            status.Add(resultado.Context.Response.StatusCode);
        }

        return status;
    }

    private static ClaimsPrincipal Usuario(IEnumerable<string> papeis) =>
        new(new ClaimsIdentity(papeis.Select(papel => new Claim("role", papel)), "Bearer", "preferred_username", "role"));
}
