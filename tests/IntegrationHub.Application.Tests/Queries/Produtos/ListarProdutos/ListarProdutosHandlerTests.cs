using FakeItEasy;
using IntegrationHub.Application.Commands.Auditoria.RegistrarAuditoria;
using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.Queries.Produtos.ListarProdutos;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Application.TransferObjects.Produtos;
using IntegrationHub.Domain.Auditoria;
using Wolverine;

namespace IntegrationHub.Application.Tests.Queries.Produtos.ListarProdutos;

public sealed class ListarProdutosHandlerTests
{
    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Analista Teste");

    private readonly ICrmProdutoPort _crm = A.Fake<ICrmProdutoPort>();
    private readonly IMessageBus _bus = A.Fake<IMessageBus>();

    // Sem o filtro, o port recebe nulo e traz os ativos e os inativos.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task DeveRepassarOAtivoComoVeio_QuandoListar(bool? ativo)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var produtos = Produtos(3);
        A.CallTo(() => _crm.ListarAsync("Pro", ativo, 40, 21, cancellationToken)).Returns(produtos);

        var pagina = await Handler().Handle(new ListarProdutosRequest("Pro", ativo, Autor, 3, 20), cancellationToken);

        pagina.Itens.ShouldBe(produtos);
        pagina.Pagina.ShouldBe(3);
        pagina.TemProximaPagina.ShouldBeFalse();
    }

    [Fact]
    public async Task DeveMarcarAProximaPaginaEGravarSucesso_QuandoVierUmProdutoAlemDaPagina()
    {
        var registros = Capturar();
        var produtos = Produtos(21);
        A.CallTo(() => _crm.ListarAsync(null, null, 0, 21, A<CancellationToken>._)).Returns(produtos);

        var pagina = await Handler().Handle(new ListarProdutosRequest(null, null, Autor), TestContext.Current.CancellationToken);

        pagina.Itens.ShouldBe(produtos.Take(20));
        pagina.TemProximaPagina.ShouldBeTrue();
        var registro = registros.ShouldHaveSingleItem();
        registro.Acao.ShouldBe(AcaoAuditoria.Consultar);
        registro.Objeto.ShouldBe(ObjetoAuditoria.Produto);
        registro.Autor.ShouldBe(Autor);
        registro.Alvo.ShouldBe(new AlvoAuditoriaDto(null, null, null));
        registro.Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
        registro.CamposAlterados.ShouldBeEmpty();
        registro.Perfil.ShouldBeNull();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task DeveResponderListaVaziaEGravarSucesso_QuandoNenhumProdutoAtenderAosFiltros()
    {
        var registros = Capturar();
        A.CallTo(() => _crm.ListarAsync("Inexistente", false, 0, 21, A<CancellationToken>._)).Returns([]);

        var pagina = await Handler().Handle(new ListarProdutosRequest("Inexistente", false, Autor), TestContext.Current.CancellationToken);

        pagina.Itens.ShouldBeEmpty();
        pagina.TemProximaPagina.ShouldBeFalse();
        registros.ShouldHaveSingleItem().Resultado.ShouldBe(ResultadoAuditoria.Sucesso);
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
        A.CallTo(() => _crm.ListarAsync(A<string?>._, A<bool?>._, A<int>._, A<int>._, A<CancellationToken>._)).ThrowsAsync(falha);

        var erro = await Should.ThrowAsync<Exception>(
            () => Handler().Handle(new ListarProdutosRequest(null, true, Autor), TestContext.Current.CancellationToken));

        erro.ShouldBeSameAs(falha);
        var registro = registros.ShouldHaveSingleItem();
        registro.Objeto.ShouldBe(ObjetoAuditoria.Produto);
        registro.Resultado.ShouldBe(ResultadoAuditoria.Falha);
        A.CallTo(() => _bus.InvokeAsync(A<object>._, CancellationToken.None, A<TimeSpan?>._)).MustHaveHappenedOnceExactly();
    }

    // O Wolverine escreve no log o texto da mensagem que falhou; o nome de quem consultou é dado pessoal.
    [Fact]
    public void DeveNaoMostrarONomeDoAutor_QuandoConverterEmTexto()
    {
        $"{new ListarProdutosRequest("Pro", true, Autor, 2, 10)}".ShouldBe(
            "ListarProdutosRequest { Nome = Pro, Ativo = True, Autor = AutorDto { Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f }, " +
            "Pagina = 2, TamanhoPagina = 10 }");
    }

    // O texto da query chega ao log antes da validação: o retorno de carro e a quebra de linha saem como texto.
    [Fact]
    public void DeveEscreverOTextoDaRotaNumaLinhaSo_QuandoConverterEmTexto()
    {
        $"{new ListarProdutosRequest("Pro\r\nfail: forjada", true, Autor, 2, 10)}".ShouldBe(
            @"ListarProdutosRequest { Nome = Pro\r\nfail: forjada, Ativo = True, " +
            "Autor = AutorDto { Id = 6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f }, Pagina = 2, TamanhoPagina = 10 }");
    }

    private ListarProdutosHandler Handler() => new(_crm, _bus);

    private List<RegistrarAuditoriaRequest> Capturar()
    {
        var registros = new List<RegistrarAuditoriaRequest>();
        A.CallTo(() => _bus.InvokeAsync(A<object>._, A<CancellationToken>._, A<TimeSpan?>._))
            .Invokes((object mensagem, CancellationToken _, TimeSpan? _) => registros.Add((RegistrarAuditoriaRequest)mensagem));

        return registros;
    }

    private static List<ProdutoDto> Produtos(int quantidade) =>
        Enumerable.Range(1, quantidade)
            .Select(numero => new ProdutoDto($"01tgL00000Ab3C{numero:D2}AI", $"Produto Teste {numero:D2}", $"PT-{numero:D2}", "Serviço", true))
            .ToList();
}
