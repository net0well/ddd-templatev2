using FakeItEasy;
using IntegrationHub.Application.Abstractions;
using IntegrationHub.Application.Common.Pagination;
using IntegrationHub.Application.Queries.Auditoria.ListarRegistrosAuditoria;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Auditoria;
using Microsoft.Extensions.Time.Testing;

namespace IntegrationHub.Application.Tests.Queries.Auditoria.ListarRegistrosAuditoria;

public sealed class ListarRegistrosAuditoriaHandlerTests
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 11, 13, 0, 0, TimeSpan.Zero);

    private readonly IRegistroAuditoriaQueries _registros = A.Fake<IRegistroAuditoriaQueries>();
    private readonly FakeTimeProvider _relogio = new(Agora);

    [Fact]
    public async Task DeveUsarOsUltimosSeteDias_QuandoNaoInformarOPeriodo()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var esperada = Pagina();
        A.CallTo(() => _registros.ListarAsync(
                new FiltroAuditoriaDto(new DateTimeOffset(2026, 12, 4, 13, 0, 0, TimeSpan.Zero), Agora, null, null), 1, 50, cancellationToken))
            .Returns(esperada);

        var pagina = await new ListarRegistrosAuditoriaHandler(_registros, _relogio)
            .Handle(new ListarRegistrosAuditoriaRequest(null, null, null, null), cancellationToken);

        pagina.ShouldBeSameAs(esperada);
    }

    [Fact]
    public async Task DeveIrAteAgora_QuandoInformarSoOInicio()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var de = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
        var esperada = Pagina();
        A.CallTo(() => _registros.ListarAsync(new FiltroAuditoriaDto(de, Agora, null, null), 1, 50, cancellationToken)).Returns(esperada);

        var pagina = await new ListarRegistrosAuditoriaHandler(_registros, _relogio)
            .Handle(new ListarRegistrosAuditoriaRequest(de, null, null, null), cancellationToken);

        pagina.ShouldBeSameAs(esperada);
    }

    [Fact]
    public async Task DeveRepassarTodosOsFiltros_QuandoInformarPeriodoAcaoAutorEPagina()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var de = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
        var ate = new DateTimeOffset(2026, 11, 2, 0, 0, 0, TimeSpan.Zero);
        var esperada = Pagina();
        A.CallTo(() => _registros.ListarAsync(new FiltroAuditoriaDto(de, ate, AcaoAuditoria.Excluir, "Admin"), 3, 10, cancellationToken))
            .Returns(esperada);

        var pagina = await new ListarRegistrosAuditoriaHandler(_registros, _relogio)
            .Handle(new ListarRegistrosAuditoriaRequest(de, ate, AcaoAuditoria.Excluir, "Admin", Pagina: 3, TamanhoPagina: 10), cancellationToken);

        pagina.ShouldBeSameAs(esperada);
    }

    // O Wolverine escreve a mensagem que falhou no log de erro: o filtro de quem fez é o começo de um nome.
    [Fact]
    public void DeveNaoMostrarOAutor_QuandoConverterEmTexto()
    {
        var request = new ListarRegistrosAuditoriaRequest(null, null, AcaoAuditoria.Desativar, "Ana Teste", 2, 50);

        var texto = $"{request}";

        texto.ShouldNotContain("Ana Teste");
        texto.ShouldBe("ListarRegistrosAuditoriaRequest { De = , Ate = , Acao = Desativar, Pagina = 2, TamanhoPagina = 50 }");
    }

    private static PagedResponse<RegistroAuditoriaDto> Pagina() =>
        new([new RegistroAuditoriaDto(Guid.Parse("0193b3a0-7c2e-7000-8000-000000000001"), Agora, AcaoAuditoria.Criar,
            ObjetoAuditoria.Usuario, "Admin Teste", "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77", "Ana Teste", "ana.teste@exemplo.com",
            ResultadoAuditoria.Sucesso, [], null, null)],
            1, 50, TemProximaPagina: false);
}
