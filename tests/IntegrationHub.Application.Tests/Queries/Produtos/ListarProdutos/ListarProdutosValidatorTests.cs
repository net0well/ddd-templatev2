using IntegrationHub.Application.Queries.Produtos.ListarProdutos;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Tests.Queries.Produtos.ListarProdutos;

public sealed class ListarProdutosValidatorTests
{
    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Analista Teste");

    private readonly ListarProdutosValidator _validator = new();

    [Fact]
    public void DeveAceitar_QuandoEstiverNosLimites()
    {
        ListarProdutosRequest[] aceitos =
        [
            new(null, null, Autor),
            new(string.Empty, false, Autor),
            new(new string('a', 80), true, Autor, Pagina: 1, TamanhoPagina: 100),
            new(null, null, Autor, Pagina: 101, TamanhoPagina: 20),
        ];

        aceitos.Select(request => _validator.Validate(request)).ShouldAllBe(resultado => resultado.IsValid);
    }

    [Fact]
    public void DeveRecusarONome_QuandoPassarDe80Caracteres()
    {
        var resultado = _validator.Validate(new ListarProdutosRequest(new string('a', 81), null, Autor));

        resultado.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(ListarProdutosRequest.Nome));
    }

    // As regras de página da lista de leads; 102 x 20 pula 2.020 registros.
    [Theory]
    [InlineData(0, 20, nameof(ListarProdutosRequest.Pagina))]
    [InlineData(1, 0, nameof(ListarProdutosRequest.TamanhoPagina))]
    [InlineData(1, 101, nameof(ListarProdutosRequest.TamanhoPagina))]
    [InlineData(102, 20, nameof(ListarProdutosRequest.Pagina))]
    public void DeveRecusarAPaginaOuOTamanho_QuandoSairDosLimites(int pagina, int tamanhoPagina, string campo)
    {
        var resultado = _validator.Validate(new ListarProdutosRequest(null, null, Autor, pagina, tamanhoPagina));

        resultado.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(campo);
    }
}
