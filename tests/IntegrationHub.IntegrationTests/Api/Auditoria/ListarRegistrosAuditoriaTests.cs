using System.Globalization;
using System.Text.Json;
using Alba;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using IntegrationHub.Persistence.Context;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.IntegrationTests.Api.Auditoria;

public sealed class ListarRegistrosAuditoriaTests(Infraestrutura infraestrutura)
{
    private const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";
    private const string AlvoId = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";
    private const string TraceId = "0af7651916cd43dd8448eb211c80319c";

    private static readonly string TokenAdmin = TokenTeste.Gerar(AutorId, ["hub.admin", "hub.analista"], nomeCompleto: "Admin Teste");

    [Fact]
    public async Task DeveListarDoMaisRecenteCinquentaPorPagina_QuandoUmHubAdminChamar()
    {
        await using var host = await AppTeste.IniciarAsync(infraestrutura);
        var agora = TimeProvider.System.GetUtcNow();
        // 51 registros nos últimos 7 dias, gravados do mais antigo ao mais novo, e um de 8 dias atrás, fora do período padrão.
        var dentro = Enumerable.Range(0, 51)
            .Select(minutos => Registro($"Alvo {minutos:00}", AcaoAuditoria.Desativar, "Admin Teste", agora.AddHours(-1).AddMinutes(-minutos)))
            .Reverse()
            .ToList();
        await GravarAsync(host, [.. dentro, Registro("Alvo antigo", AcaoAuditoria.Desativar, "Admin Teste", agora.AddDays(-8))]);

        var primeira = await ListarAsync(host, "/api/v1/auditoria", 200);
        var segunda = await ListarAsync(host, "/api/v1/auditoria?pagina=2", 200);

        primeira.Context.Response.Headers.CacheControl.ToString().ShouldBe("no-store,no-cache");
        var paginaUm = await primeira.ReadAsJsonAsync<JsonElement>();
        var paginaDois = await segunda.ReadAsJsonAsync<JsonElement>();
        paginaUm.GetProperty("tamanhoPagina").GetInt32().ShouldBe(50);
        paginaUm.GetProperty("temProximaPagina").GetBoolean().ShouldBeTrue();
        Alvos(paginaUm).ShouldBe(Enumerable.Range(0, 50).Select(minutos => $"Alvo {minutos:00}"));
        Alvos(paginaDois).ShouldBe(["Alvo 50"]);
        paginaDois.GetProperty("temProximaPagina").GetBoolean().ShouldBeFalse();
        var maisRecente = paginaUm.GetProperty("itens")[0];
        maisRecente.EnumerateObject().Select(campo => campo.Name).ShouldBe(
            ["id", "quando", "acao", "objeto", "autorNome", "alvoNome", "alvoEmail", "resultado", "camposAlterados", "perfil", "traceId"]);
        ($"{maisRecente.GetProperty("acao").GetString()}|{maisRecente.GetProperty("autorNome").GetString()}|{maisRecente.GetProperty("alvoEmail").GetString()}|" +
         $"{maisRecente.GetProperty("resultado").GetString()}|{maisRecente.GetProperty("perfil").GetString()}|{maisRecente.GetProperty("traceId").GetString()}")
            .ShouldBe($"Desativar|Admin Teste|alvo@exemplo.com|Sucesso|Analista|{TraceId}");
        maisRecente.GetProperty("quando").GetDateTimeOffset().ShouldBe(dentro[^1].Quando, TimeSpan.FromMilliseconds(1));
        maisRecente.GetProperty("quando").GetString().ShouldEndWith("+00:00");
    }

    [Fact]
    public async Task DeveAplicarOPeriodoAAcaoEOAutor_QuandoFiltrar()
    {
        await using var host = await AppTeste.IniciarAsync(infraestrutura);
        var de = new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.Zero);
        var ate = new DateTimeOffset(2026, 12, 11, 0, 0, 0, TimeSpan.Zero);
        await GravarAsync(host,
        [
            Registro("dentro", AcaoAuditoria.Excluir, "Admin Teste", de),
            Registro("fora: no fim do período", AcaoAuditoria.Excluir, "Admin Teste", ate),
            Registro("fora: outra ação", AcaoAuditoria.Criar, "Admin Teste", de.AddDays(1)),
            Registro("fora: outro autor", AcaoAuditoria.Excluir, "Bruno Souza", de.AddDays(2)),
        ]);

        var resultado = await ListarAsync(host,
            $"/api/v1/auditoria?de={Uri.EscapeDataString(de.ToString("O", CultureInfo.InvariantCulture))}&ate=2026-12-11T00:00:00Z&acao=Excluir&autor=admin", 200);

        Alvos(await resultado.ReadAsJsonAsync<JsonElement>()).ShouldBe(["dentro"]);
    }

    [Fact]
    public async Task DeveResponder400_QuandoODeVierDepoisDoAte()
    {
        await using var host = await AppTeste.IniciarAsync(infraestrutura);

        var resultado = await ListarAsync(host, "/api/v1/auditoria?de=2026-12-11T00:00:00Z&ate=2026-12-04T00:00:00Z", 400);

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("comum.validacao");
        problema.GetProperty("errors").GetProperty("de")[0].GetString().ShouldBe("A data inicial deve ser anterior à final.");
    }

    // O deslocamento da página passa do maior int: a página só vem vazia, sem erro.
    [Fact]
    public async Task DeveResponderPaginaVazia_QuandoAPaginaForMuitoAlta()
    {
        await using var host = await AppTeste.IniciarAsync(infraestrutura);
        await GravarAsync(host, [Registro("único", AcaoAuditoria.Criar, "Admin Teste", TimeProvider.System.GetUtcNow().AddHours(-1))]);

        var resultado = await ListarAsync(host, $"/api/v1/auditoria?pagina={int.MaxValue}&tamanhoPagina=100", 200);

        var pagina = await resultado.ReadAsJsonAsync<JsonElement>();
        Alvos(pagina).ShouldBeEmpty();
        pagina.GetProperty("temProximaPagina").GetBoolean().ShouldBeFalse();
    }

    private static RegistroAuditoria Registro(string alvoNome, AcaoAuditoria acao, string autorNome, DateTimeOffset quando) =>
        RegistroAuditoria.Registrar(acao, ObjetoAuditoria.Usuario, AutorId, autorNome, AlvoId, alvoNome, "alvo@exemplo.com",
            ResultadoAuditoria.Sucesso, [], PerfilUsuario.Analista, TraceId, quando);

    private static async Task GravarAsync(IAlbaHost host, IEnumerable<RegistroAuditoria> registros)
    {
        using var escopo = host.Services.CreateScope();
        var contexto = escopo.ServiceProvider.GetRequiredService<IntegrationHubDbContext>();
        contexto.RegistrosAuditoria.AddRange(registros);
        await contexto.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static IEnumerable<string?> Alvos(JsonElement pagina) =>
        pagina.GetProperty("itens").EnumerateArray().Select(item => item.GetProperty("alvoNome").GetString());

    private static Task<IScenarioResult> ListarAsync(IAlbaHost host, string url, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            cenario.WithBearerToken(TokenAdmin);
            cenario.StatusCodeShouldBe(status);
        });
}
