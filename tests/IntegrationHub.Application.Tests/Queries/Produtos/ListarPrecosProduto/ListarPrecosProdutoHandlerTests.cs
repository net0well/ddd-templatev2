using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.Queries.Produtos.ListarPrecosProduto;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Produtos;
using IntegrationHub.Domain.Auditoria;
using Wolverine;

namespace IntegrationHub.Application.Tests.Queries.Produtos.ListarPrecosProduto;

public sealed class ListarPrecosProdutoHandlerTests
{
    private const string IdCrm = "01tgL00000Ab3CdQAJ";

    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Analista Teste");

    private readonly ICrmProdutoPort _crm = A.Fake<ICrmProdutoPort>();
    private readonly IMessageBus _bus = A.Fake<IMessageBus>();

    [Fact]
    public async Task DeveDevolverOsPrecosEGravarSucessoComOIdCrmDoProduto_QuandoOProdutoTiverPrecos()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var registros = Capturar();
        PrecoProdutoDto[] precos =
        [
            new("01ugL00000Cd4EfQAJ", "Catálogo Padrão", 1500.50m, Ativo: true),
            new("01ugL00000Cd4EgQAJ", "Catálogo Parceiros", 1350m, Ativo: true),
        ];
        A.CallTo(() => _crm.ListarPrecosAsync(IdCrm, cancellationToken)).Returns(precos);

        var resultado = await Handler().Handle(new ListarPrecosProdutoRequest(IdCrm, Autor), cancellationToken);

        resultado.Itens.ShouldBe(precos);
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Consultar);
        registro.Objeto.ShouldBe(ObjetoAuditoria.PrecoProduto);
        registro.Autor.ShouldBe(Autor);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(IdCrm));
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.CamposAlterados.ShouldBeEmpty();
        registro.Perfil.ShouldBeNull();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    // O produto existe, mas sem entrada ativa num catálogo ativo.
    [Fact]
    public async Task DeveDevolverListaVaziaEGravarSucesso_QuandoOProdutoNaoTiverPrecoAtivo()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.ListarPrecosAsync(IdCrm, A<CancellationToken>._)).Returns(Array.Empty<PrecoProdutoDto>());

        var resultado = await Handler().Handle(new ListarPrecosProdutoRequest(IdCrm, Autor), TestContext.Current.CancellationToken);

        resultado.Itens.ShouldBeEmpty();
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(IdCrm));
    }

    [Fact]
    public async Task DeveLancar404EGravarFalha_QuandoOProdutoNaoExistir()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.ListarPrecosAsync(IdCrm, A<CancellationToken>._)).Returns((IReadOnlyList<PrecoProdutoDto>?)null);

        var erro = await Should.ThrowAsync<NotFoundException>(
            () => Handler().Handle(new ListarPrecosProdutoRequest(IdCrm, Autor), TestContext.Current.CancellationToken));

        erro.Codigo.ShouldBe("produtos.produto_nao_encontrado");
        erro.Message.ShouldBe("Produto não encontrado no Salesforce.");
        var registro = registros.ShouldHaveSingleItem();
        registro.Objeto.ShouldBe(ObjetoAuditoria.PrecoProduto);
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
        A.CallTo(() => _crm.ListarPrecosAsync(IdCrm, A<CancellationToken>._)).ThrowsAsync(falha);

        var erro = await Should.ThrowAsync<Exception>(
            () => Handler().Handle(new ListarPrecosProdutoRequest(IdCrm, Autor), TestContext.Current.CancellationToken));

        erro.ShouldBeSameAs(falha);
        var registro = registros.ShouldHaveSingleItem();
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        registro.Alvo.ShouldBe(AlvoAuditoriaDto.SoId(IdCrm));
    }

    // O Wolverine escreve no log o texto da mensagem que falhou; o nome de quem consultou é dado pessoal.
    [Fact]
    public void DeveNaoMostrarONomeDoAutor_QuandoConverterEmTexto()
    {
        $"{new ListarPrecosProdutoRequest(IdCrm, Autor)}".ShouldBe(
            $"ListarPrecosProdutoRequest {{ IdCrm = {IdCrm}, Autor = AutorDto {{ Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f }} }}");
    }

    // O idCrm da rota chega ao log antes da validação: o retorno de carro e a quebra de linha saem como texto.
    [Fact]
    public void DeveEscreverOTextoDaRotaNumaLinhaSo_QuandoConverterEmTexto()
    {
        $"{new ListarPrecosProdutoRequest("x\r\nfail: forjada", Autor)}".ShouldBe(
            @"ListarPrecosProdutoRequest { IdCrm = x\r\nfail: forjada, Autor = AutorDto { Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f } }");
    }

    private ListarPrecosProdutoHandler Handler() => new(_crm, _bus);

    private List<RegistrarAuditoriaRequest> Capturar()
    {
        var registros = new List<RegistrarAuditoriaRequest>();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken _, TimeSpan? _) => registros.Add((RegistrarAuditoriaRequest)mensagem));

        return registros;
    }
}
