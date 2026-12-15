using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.Queries.Casos.ListarCasos;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Casos;
using IntegrationHub.Domain.Auditoria;
using Wolverine;

namespace IntegrationHub.Application.Tests.Queries.Casos.ListarCasos;

public sealed class ListarCasosHandlerTests
{
    private const string ContaIdCrm = "001gL00000Qm3BzQAJ";

    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Analista Teste");

    private readonly ICrmCasoPort _crm = A.Fake<ICrmCasoPort>();
    private readonly IMessageBus _bus = A.Fake<IMessageBus>();

    [Fact]
    public async Task DevePedirOSaltoEUmCasoAMaisEMarcarAProximaPagina_QuandoVierUmCasoAlemDaPagina()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var casos = Casos(11);
        A.CallTo(() => _crm.ListarAsync(ContaIdCrm, "New", 10, 11, cancellationToken)).Returns(casos);

        var pagina = await Handler().Handle(new ListarCasosRequest(ContaIdCrm, "New", Autor, 2, 10), cancellationToken);

        pagina.Itens.ShouldBe(casos.Take(10));
        pagina.Pagina.ShouldBe(2);
        pagina.TamanhoPagina.ShouldBe(10);
        pagina.TemProximaPagina.ShouldBeTrue();
    }

    // Uma conta sem casos, ou um id de outro objeto, só traz a lista vazia.
    [Fact]
    public async Task DeveResponderListaVaziaEGravarSucesso_QuandoNenhumCasoAtenderAosFiltros()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.ListarAsync(ContaIdCrm, null, 0, 21, A<CancellationToken>._)).Returns([]);

        var pagina = await Handler().Handle(new ListarCasosRequest(ContaIdCrm, null, Autor), TestContext.Current.CancellationToken);

        pagina.Itens.ShouldBeEmpty();
        pagina.TemProximaPagina.ShouldBeFalse();
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Consultar);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Caso);
        registro.Autor.ShouldBe(Autor);
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(null, null, null));
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.CamposAlterados.ShouldBeEmpty();
        registro.Perfil.ShouldBeNull();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    // 503 quando o Salesforce está fora; 500 quando responde o que o hub não espera.
    [Theory]
    [InlineData(503)]
    [InlineData(500)]
    public async Task DeveGravarFalhaERelancarAMesmaExcecao_QuandoOSalesforceFalhar(int status)
    {
        var registros = Capturar();
        Exception falha = status == 503
            ? new ServiceUnavailableException("comum.salesforce_indisponivel", "O Salesforce não respondeu.")
            : new InvalidOperationException("O Salesforce recusou a consulta.");
        A.CallTo(() => _crm.ListarAsync(A<string?>._, A<string?>._, A<int>._, A<int>._, A<CancellationToken>._)).ThrowsAsync(falha);

        var erro = await Should.ThrowAsync<Exception>(
            () => Handler().Handle(new ListarCasosRequest(null, null, Autor), TestContext.Current.CancellationToken));

        erro.ShouldBeSameAs(falha);
        var registro = registros.ShouldHaveSingleItem();
        registro.Objeto.ShouldBe(ObjetoAuditoria.Caso);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    // O Wolverine escreve no log o texto da mensagem que falhou; o nome de quem consultou é dado pessoal.
    [Fact]
    public void DeveNaoMostrarONomeDoAutor_QuandoConverterEmTexto()
    {
        $"{new ListarCasosRequest(ContaIdCrm, "New", Autor, 2, 10)}".ShouldBe(
            $"ListarCasosRequest {{ ContaIdCrm = {ContaIdCrm}, Status = New, Autor = AutorDto {{ Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f }}, " +
            "Pagina = 2, TamanhoPagina = 10 }");
    }

    // O texto da query chega ao log antes da validação: o retorno de carro e a quebra de linha saem como texto.
    [Fact]
    public void DeveEscreverOTextoDaRotaNumaLinhaSo_QuandoConverterEmTexto()
    {
        $"{new ListarCasosRequest("x\r\nconta", "y\nfail: forjada", Autor, 2, 10)}".ShouldBe(
            @"ListarCasosRequest { ContaIdCrm = x\r\nconta, Status = y\nfail: forjada, " +
            "Autor = AutorDto { Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f }, Pagina = 2, TamanhoPagina = 10 }");
    }

    private ListarCasosHandler Handler() => new(_crm, _bus);

    private List<RegistrarAuditoriaRequest> Capturar()
    {
        var registros = new List<RegistrarAuditoriaRequest>();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken _, TimeSpan? _) => registros.Add((RegistrarAuditoriaRequest)mensagem));

        return registros;
    }

    private static List<CasoDto> Casos(int quantidade) =>
        Enumerable.Range(1, quantidade)
            .Select(numero => new CasoDto($"500gL00000Ab3C{numero:D2}AI", $"000010{numero:D2}", $"Caso Teste {numero:D2}", "New", "Medium",
                "Web", ContaIdCrm, new DateTimeOffset(2026, 12, 9, 16, 21, 33, TimeSpan.Zero), null))
            .ToList();
}
