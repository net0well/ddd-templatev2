using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Auditoria;
using IntegrationHub.Domain.Usuarios;
using IntegrationHub.Persistence.Context;
using IntegrationHub.Persistence.Queries;
using Microsoft.EntityFrameworkCore;

namespace IntegrationHub.IntegrationTests.Persistence.Queries;

public sealed class RegistroAuditoriaQueriesTests(Infraestrutura infraestrutura)
{
    private static readonly DateTimeOffset De = new(2026, 12, 4, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Ate = new(2026, 12, 11, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DeveAplicarTodosOsFiltrosJuntos_QuandoFiltrar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        // Gravados fora da ordem de tempo; só os dois primeiros atendem a todos os filtros.
        var banco = await GravarAsync(
        [
            Registro("dentro, no começo do período", AcaoAuditoria.Desativar, "Admin Teste", De),
            Registro("dentro, nome em maiúsculas", AcaoAuditoria.Desativar, "ADMINISTRADORA Ana", De.AddDays(3)),
            Registro("fora: no fim do período", AcaoAuditoria.Desativar, "Admin Teste", Ate),
            Registro("fora: antes do período", AcaoAuditoria.Desativar, "Admin Teste", De.AddTicks(-1)),
            Registro("fora: outra ação", AcaoAuditoria.Reativar, "Admin Teste", De.AddDays(1)),
            Registro("fora: o nome não começa com o termo", AcaoAuditoria.Desativar, "Maria Admin", De.AddDays(2)),
        ], cancellationToken);
        await using var contexto = Contexto(banco);

        var pagina = await new RegistroAuditoriaQueries(contexto)
            .ListarAsync(new FiltroAuditoriaDto(De, Ate, AcaoAuditoria.Desativar, "admin"), 1, 50, cancellationToken);

        pagina.Itens.Select(item => item.AlvoNome).ShouldBe(["dentro, nome em maiúsculas", "dentro, no começo do período"]);
        pagina.TemProximaPagina.ShouldBeFalse();
    }

    [Fact]
    public async Task DeveOrdenarPorQuandoEIdDecrescentes_QuandoListar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var empatados = new[] { Registro("empate 1", AcaoAuditoria.Criar, "Admin Teste", De.AddHours(5)),
            Registro("empate 2", AcaoAuditoria.Criar, "Admin Teste", De.AddHours(5)) };
        var maisAntigo = Registro("mais antigo", AcaoAuditoria.Editar, "Admin Teste", De.AddHours(1));
        var maisNovo = Registro("mais novo", AcaoAuditoria.Excluir, "Admin Teste", De.AddHours(9));
        var banco = await GravarAsync([maisAntigo, empatados[0], maisNovo, empatados[1]], cancellationToken);
        await using var contexto = Contexto(banco);
        var consultas = new RegistroAuditoriaQueries(contexto);
        var filtro = new FiltroAuditoriaDto(De, Ate, null, null);

        var primeira = await consultas.ListarAsync(filtro, 1, 2, cancellationToken);
        var segunda = await consultas.ListarAsync(filtro, 2, 2, cancellationToken);

        // No empate de hora, o id maior vem antes (o PostgreSQL compara o uuid na ordem do texto).
        var empateEmOrdem = empatados.OrderByDescending(registro => registro.Id.ToString("N"), StringComparer.Ordinal).Select(registro => registro.Id);
        primeira.Itens.Select(item => item.Id).ShouldBe([maisNovo.Id, empateEmOrdem.First()]);
        primeira.TemProximaPagina.ShouldBeTrue();
        segunda.Itens.Select(item => item.Id).ShouldBe([empateEmOrdem.Last(), maisAntigo.Id]);
        segunda.TemProximaPagina.ShouldBeFalse();
    }

    [Fact]
    public async Task DeveTrazerCadaCampoDoRegistro_QuandoListar()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var troca = RegistroAuditoria.Registrar(AcaoAuditoria.TrocarPerfil, ObjetoAuditoria.Usuario, "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f",
            "Admin Teste", "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77", "Ana Teste", "ana.teste@exemplo.com", ResultadoAuditoria.Falha,
            ["nome"], PerfilUsuario.Administrador, "0af7651916cd43dd8448eb211c80319c", De.AddHours(2));
        var banco = await GravarAsync([troca], cancellationToken);
        await using var contexto = Contexto(banco);

        var pagina = await new RegistroAuditoriaQueries(contexto).ListarAsync(new FiltroAuditoriaDto(De, Ate, null, null), 1, 50, cancellationToken);

        var item = pagina.Itens.ShouldHaveSingleItem();
        item.ShouldBeEquivalentTo(new RegistroAuditoriaDto(troca.Id, De.AddHours(2), AcaoAuditoria.TrocarPerfil, ObjetoAuditoria.Usuario,
            "Admin Teste", "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77", "Ana Teste", "ana.teste@exemplo.com", ResultadoAuditoria.Falha,
            new[] { "nome" }, PerfilUsuario.Administrador, "0af7651916cd43dd8448eb211c80319c"));
    }

    [Fact]
    public async Task DeveTrazerSoAsConsultasComOObjetoEOAlvoId_QuandoFiltrarPorConsultar()
    {
        const string idCrmProduto = "01tgL00000Ab3CdQAJ";
        var cancellationToken = TestContext.Current.CancellationToken;
        var banco = await GravarAsync(
        [
            RegistroSalesforce(AcaoAuditoria.Consultar, ObjetoAuditoria.Lead, null, De.AddHours(1)),
            RegistroSalesforce(AcaoAuditoria.Atualizar, ObjetoAuditoria.Contato, "003gL00000Lw5S3QAJ", De.AddHours(2)),
            RegistroSalesforce(AcaoAuditoria.Consultar, ObjetoAuditoria.PrecoProduto, idCrmProduto, De.AddHours(3)),
            Registro("Ana Teste", AcaoAuditoria.Editar, "Admin Teste", De.AddHours(4)),
        ], cancellationToken);
        await using var contexto = Contexto(banco);

        var pagina = await new RegistroAuditoriaQueries(contexto)
            .ListarAsync(new FiltroAuditoriaDto(De, Ate, AcaoAuditoria.Consultar, null), 1, 50, cancellationToken);

        pagina.Itens.Select(item => $"{item.Acao}|{item.Objeto}|{item.AlvoId}").ShouldBe(
            [$"Consultar|PrecoProduto|{idCrmProduto}", "Consultar|Lead|"]);
        pagina.Itens.ShouldAllBe(item => item.AlvoNome == null && item.AlvoEmail == null && item.CamposAlterados.Count == 0);
    }

    [Fact]
    public async Task DeveConverterOPeriodoParaUtc_QuandoOFiltroVierEmOutroFuso()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var banco = await GravarAsync(
        [
            Registro("às 02:59 UTC", AcaoAuditoria.Criar, "Admin Teste", De.AddHours(2).AddMinutes(59)),
            Registro("às 03:00 UTC", AcaoAuditoria.Criar, "Admin Teste", De.AddHours(3)),
        ], cancellationToken);
        await using var contexto = Contexto(banco);
        // Meia-noite em Brasília é 03:00 UTC.
        var meiaNoiteEmBrasilia = new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.FromHours(-3));

        var pagina = await new RegistroAuditoriaQueries(contexto)
            .ListarAsync(new FiltroAuditoriaDto(meiaNoiteEmBrasilia, Ate, null, null), 1, 50, cancellationToken);

        pagina.Itens.Select(item => item.AlvoNome).ShouldBe(["às 03:00 UTC"]);
    }

    private static RegistroAuditoria Registro(string alvoNome, AcaoAuditoria acao, string autorNome, DateTimeOffset quando) =>
        RegistroAuditoria.Registrar(acao, ObjetoAuditoria.Usuario, "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", autorNome, null, alvoNome, null,
            ResultadoAuditoria.Sucesso, [], null, null, quando);

    private static RegistroAuditoria RegistroSalesforce(AcaoAuditoria acao, ObjetoAuditoria objeto, string? alvoId, DateTimeOffset quando) =>
        RegistroAuditoria.Registrar(acao, objeto, "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Analista Teste", alvoId, null, null,
            ResultadoAuditoria.Sucesso, [], null, null, quando);

    private async Task<string> GravarAsync(IEnumerable<RegistroAuditoria> registros, CancellationToken cancellationToken)
    {
        var banco = await infraestrutura.CriarBancoComMigrationsAsync(cancellationToken);
        await using var contexto = Contexto(banco);
        contexto.RegistrosAuditoria.AddRange(registros);
        await contexto.SaveChangesAsync(cancellationToken);

        return banco;
    }

    private static IntegrationHubDbContext Contexto(string banco)
    {
        var opcoes = new DbContextOptionsBuilder<IntegrationHubDbContext>();
        IntegrationHubDbContextOptions.Configurar(opcoes, banco);

        return new IntegrationHubDbContext(opcoes.Options);
    }
}
