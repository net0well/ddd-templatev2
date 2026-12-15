using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.Queries.Produtos.ObterProduto;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Produtos;
using IntegrationHub.Domain.Auditoria;
using Wolverine;

namespace IntegrationHub.Application.Tests.Queries.Produtos.ObterProduto;

public sealed class ObterProdutoHandlerTests
{
    private const string IdCrm = "01tgL00000Ab3CdQAJ";

    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Analista Teste");
    private static readonly ProdutoDto Inativo = new(IdCrm, "Produto Teste Inativo", "PT-09", "Serviço", Ativo: false);

    private readonly ICrmProdutoPort _crm = A.Fake<ICrmProdutoPort>();
    private readonly IMessageBus _bus = A.Fake<IMessageBus>();

    // Ativo ou inativo, o produto que existe é devolvido.
    [Fact]
    public async Task DeveDevolverOProdutoEGravarSucessoComOIdCrmNoAlvo_QuandoOProdutoExistir()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var registros = Capturar();
        A.CallTo(() => _crm.ObterAsync(IdCrm, cancellationToken)).Returns(Inativo);

        var produto = await Handler().Handle(new ObterProdutoRequest(IdCrm, Autor), cancellationToken);

        produto.ShouldBe(Inativo);
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Consultar);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Produto);
        registro.Autor.ShouldBe(Autor);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(IdCrm));
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.CamposAlterados.ShouldBeEmpty();
        registro.Perfil.ShouldBeNull();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeveLancar404EGravarFalha_QuandoOProdutoNaoExistir()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.ObterAsync(IdCrm, A<CancellationToken>._)).Returns((ProdutoDto?)null);

        var erro = await Should.ThrowAsync<NotFoundException>(
            () => Handler().Handle(new ObterProdutoRequest(IdCrm, Autor), TestContext.Current.CancellationToken));

        erro.Codigo.ShouldBe("produtos.produto_nao_encontrado");
        erro.Message.ShouldBe("Produto não encontrado no Salesforce.");
        var registro = registros.ShouldHaveSingleItem();
        registro.Objeto.ShouldBe(ObjetoAuditoria.Produto);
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
            () => Handler().Handle(new ObterProdutoRequest(IdCrm, Autor), TestContext.Current.CancellationToken));

        erro.ShouldBeSameAs(falha);
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(IdCrm));
    }

    // O Wolverine escreve no log o texto da mensagem que falhou; o nome de quem consultou é dado pessoal.
    [Fact]
    public void DeveNaoMostrarONomeDoAutor_QuandoConverterEmTexto()
    {
        $"{new ObterProdutoRequest(IdCrm, Autor)}".ShouldBe(
            $"ObterProdutoRequest {{ IdCrm = {IdCrm}, Autor = AutorDto {{ Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f }} }}");
    }

    // O idCrm da rota chega ao log antes da validação: o retorno de carro e a quebra de linha saem como texto.
    [Fact]
    public void DeveEscreverOTextoDaRotaNumaLinhaSo_QuandoConverterEmTexto()
    {
        $"{new ObterProdutoRequest("x\r\nfail: forjada", Autor)}".ShouldBe(
            @"ObterProdutoRequest { IdCrm = x\r\nfail: forjada, Autor = AutorDto { Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f } }");
    }

    private ObterProdutoHandler Handler() => new(_crm, _bus);

    private List<RegistrarAuditoriaRequest> Capturar()
    {
        var registros = new List<RegistrarAuditoriaRequest>();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken _, TimeSpan? _) => registros.Add((RegistrarAuditoriaRequest)mensagem));

        return registros;
    }
}
