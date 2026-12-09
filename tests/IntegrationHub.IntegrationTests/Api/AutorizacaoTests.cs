using System.Security.Claims;
using System.Text.Json;
using Alba;
using IntegrationHub.Api.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class AutorizacaoTests(AppDeTeste app, Infraestrutura infraestrutura) : IClassFixture<AppDeTeste>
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
            cenario.WithBearerToken(TokenDeTeste.Gerar("consulta.teste", ["crm.leitura"]));
            cenario.StatusCodeShouldBe(403);
        });
        await app.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/teste/politicas/hub-admin");
            cenario.WithBearerToken(TokenDeTeste.Gerar("admin.teste", ["crm.leitura", "hub.admin"]));
            cenario.StatusCodeShouldBe(204);
        });

        var problema = await semOPapel.ReadAsJsonAsync<JsonElement>();
        semOPapel.Context.Response.ContentType.ShouldNotBeNull().ShouldStartWith("application/problem+json");
        problema.GetProperty("codigo").GetString().ShouldBe("comum.acesso_negado");
        problema.GetProperty("title").GetString().ShouldBe("Acesso negado");
        problema.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task DeveExigirOPapelDeMesmoNome_QuandoUsarCadaPolicy()
    {
        var autorizacao = app.Host.Services.GetRequiredService<IAuthorizationService>();
        (string Politica, string Papel)[] esperadas =
        [
            (Politicas.CrmLeitura, "crm.leitura"),
            (Politicas.CrmAtualizacao, "crm.atualizacao"),
            (Politicas.CrmSincronizacao, "crm.sincronizacao"),
            (Politicas.CrmExportacao, "crm.exportacao"),
            (Politicas.HubAdmin, "hub.admin")
        ];
        var todosOsPapeis = esperadas.Select(esperada => esperada.Papel).ToList();

        var resultados = new List<(string Politica, bool ComOPapel, bool ComOsOutros)>();
        foreach (var (politica, papel) in esperadas)
        {
            var comOPapel = await autorizacao.AuthorizeAsync(Usuario([papel]), politica);
            var comOsOutros = await autorizacao.AuthorizeAsync(Usuario(todosOsPapeis.Where(outro => outro != papel)), politica);
            resultados.Add((politica, comOPapel.Succeeded, comOsOutros.Succeeded));
        }

        resultados.ShouldBe(
        [
            (Politicas.CrmLeitura, true, false),
            (Politicas.CrmAtualizacao, true, false),
            (Politicas.CrmSincronizacao, true, false),
            (Politicas.CrmExportacao, true, false),
            (Politicas.HubAdmin, true, false)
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
            cenario.WithBearerToken(TokenDeTeste.Gerar("usuario-1", []));
            cenario.StatusCodeShouldBe(204);
        });

        await using var homologacao = await AppDeTeste.IniciarAsync(infraestrutura, builder => builder.UseEnvironment("Staging"));
        await using var producao = await AppDeTeste.IniciarAsync(infraestrutura, builder => builder.UseEnvironment("Production"));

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
