using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.Queries.Casos.ObterCaso;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Casos;
using IntegrationHub.Domain.Auditoria;
using Wolverine;

namespace IntegrationHub.Application.Tests.Queries.Casos.ObterCaso;

public sealed class ObterCasoHandlerTests
{
    private const string IdCrm = "500gL00000Ab3CdQAJ";

    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Analista Teste");
    private static readonly CasoDto Aberto = new(IdCrm, "00001026", "Caso Teste", "New", "Medium", "Web", "001gL00000Qm3BzQAJ",
        new DateTimeOffset(2026, 12, 9, 16, 21, 33, TimeSpan.Zero), null);

    private readonly ICrmCasoPort _crm = A.Fake<ICrmCasoPort>();
    private readonly IMessageBus _bus = A.Fake<IMessageBus>();

    [Fact]
    public async Task DeveDevolverOCasoEGravarSucessoComOIdCrmNoAlvo_QuandoOCasoExistir()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var registros = Capturar();
        A.CallTo(() => _crm.ObterAsync(IdCrm, cancellationToken)).Returns(Aberto);

        var caso = await Handler().Handle(new ObterCasoRequest(IdCrm, Autor), cancellationToken);

        caso.ShouldBe(Aberto);
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Consultar);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Caso);
        registro.Autor.ShouldBe(Autor);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(IdCrm));
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.CamposAlterados.ShouldBeEmpty();
        registro.Perfil.ShouldBeNull();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeveLancar404EGravarFalha_QuandoOCasoNaoExistir()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.ObterAsync(IdCrm, A<CancellationToken>._)).Returns((CasoDto?)null);

        var erro = await Should.ThrowAsync<NotFoundException>(
            () => Handler().Handle(new ObterCasoRequest(IdCrm, Autor), TestContext.Current.CancellationToken));

        erro.Codigo.ShouldBe("casos.caso_nao_encontrado");
        erro.Message.ShouldBe("Caso não encontrado no Salesforce.");
        var registro = registros.ShouldHaveSingleItem();
        registro.Objeto.ShouldBe(ObjetoAuditoria.Caso);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(IdCrm));
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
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
        A.CallTo(() => _crm.ObterAsync(IdCrm, A<CancellationToken>._)).ThrowsAsync(falha);

        var erro = await Should.ThrowAsync<Exception>(
            () => Handler().Handle(new ObterCasoRequest(IdCrm, Autor), TestContext.Current.CancellationToken));

        erro.ShouldBeSameAs(falha);
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(IdCrm));
    }

    // O Wolverine escreve no log o texto da mensagem que falhou; o nome de quem consultou é dado pessoal.
    [Fact]
    public void DeveNaoMostrarONomeDoAutor_QuandoConverterEmTexto()
    {
        $"{new ObterCasoRequest(IdCrm, Autor)}".ShouldBe(
            $"ObterCasoRequest {{ IdCrm = {IdCrm}, Autor = AutorDto {{ Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f }} }}");
    }

    // O idCrm da rota chega ao log antes da validação: o retorno de carro e a quebra de linha saem como texto.
    [Fact]
    public void DeveEscreverOTextoDaRotaNumaLinhaSo_QuandoConverterEmTexto()
    {
        $"{new ObterCasoRequest("x\r\nfail: forjada", Autor)}".ShouldBe(
            @"ObterCasoRequest { IdCrm = x\r\nfail: forjada, Autor = AutorDto { Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f } }");
    }

    private ObterCasoHandler Handler() => new(_crm, _bus);

    private List<RegistrarAuditoriaRequest> Capturar()
    {
        var registros = new List<RegistrarAuditoriaRequest>();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken _, TimeSpan? _) => registros.Add((RegistrarAuditoriaRequest)mensagem));

        return registros;
    }
}
