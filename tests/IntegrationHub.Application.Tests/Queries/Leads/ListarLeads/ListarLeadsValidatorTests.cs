using IntegrationHub.Application.Queries.Leads.ListarLeads;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Tests.Queries.Leads.ListarLeads;

public sealed class ListarLeadsValidatorTests
{
    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Analista Teste");

    private readonly ListarLeadsValidator _validator = new();

    [Fact]
    public void DeveAceitar_QuandoEstiverNosLimites()
    {
        ListarLeadsRequest[] aceitos =
        [
            new(null, null, Autor),
            new(string.Empty, "   ", Autor),
            new(new string('a', 80), new string('b', 80), Autor, Pagina: 1, TamanhoPagina: 1),
            new(null, null, Autor, Pagina: 1, TamanhoPagina: 100),
            // Deslocamento de exatamente 2.000 registros: (101 - 1) x 20.
            new(null, null, Autor, Pagina: 101, TamanhoPagina: 20),
        ];

        aceitos.Select(request => _validator.Validate(request)).ShouldAllBe(resultado => resultado.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void DeveRecusarAPagina_QuandoForMenorQueUm(int pagina)
    {
        var resultado = _validator.Validate(new ListarLeadsRequest(null, null, Autor, Pagina: pagina));

        resultado.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(ListarLeadsRequest.Pagina));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void DeveRecusarOTamanho_QuandoSairDe1A100(int tamanhoPagina)
    {
        var resultado = _validator.Validate(new ListarLeadsRequest(null, null, Autor, TamanhoPagina: tamanhoPagina));

        resultado.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(ListarLeadsRequest.TamanhoPagina));
    }

    // Deslocamento de 2.020 registros: (102 - 1) x 20.
    [Fact]
    public void DeveRecusarAPaginaComAMensagemDoLimite_QuandoODeslocamentoPassarDe2000()
    {
        var resultado = _validator.Validate(new ListarLeadsRequest(null, null, Autor, Pagina: 102, TamanhoPagina: 20));

        var erro = resultado.Errors.ShouldHaveSingleItem();
        erro.PropertyName.ShouldBe(nameof(ListarLeadsRequest.Pagina));
        erro.ErrorMessage.ShouldBe("Use filtros para ir além dos 2.000 primeiros registros.");
    }

    [Fact]
    public void DeveRecusarONomeEOStatus_QuandoPassaremDe80Caracteres()
    {
        var nome = _validator.Validate(new ListarLeadsRequest(new string('a', 81), null, Autor));
        var status = _validator.Validate(new ListarLeadsRequest(null, new string('b', 81), Autor));

        nome.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(ListarLeadsRequest.Nome));
        status.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(ListarLeadsRequest.Status));
    }
}
