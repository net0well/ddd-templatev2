using IntegrationHub.Application.Queries.Casos.ListarCasos;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Tests.Queries.Casos.ListarCasos;

public sealed class ListarCasosValidatorTests
{
    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Analista Teste");

    private readonly ListarCasosValidator _validator = new();

    [Fact]
    public void DeveAceitar_QuandoEstiverNosLimites()
    {
        ListarCasosRequest[] aceitos =
        [
            new(null, null, Autor),
            new(string.Empty, string.Empty, Autor),
            new("   ", "   ", Autor),
            new("001gL00000Qm3BzQAJ", new string('a', 80), Autor, Pagina: 1, TamanhoPagina: 100),
            new(null, "New", Autor, Pagina: 101, TamanhoPagina: 20),
        ];

        aceitos.Select(request => _validator.Validate(request)).ShouldAllBe(resultado => resultado.IsValid);
    }

    // A forma curta do Salesforce tem 15 caracteres.
    [Theory]
    [InlineData("001gL00000Qm3Bz")]
    [InlineData("001gL00000Qm3BzQAJX")]
    public void DeveRecusarAContaComAMensagemNoCampo_QuandoOIdCrmEstiverForaDoFormato(string contaIdCrm)
    {
        var resultado = _validator.Validate(new ListarCasosRequest(contaIdCrm, null, Autor));

        var erro = resultado.Errors.ShouldHaveSingleItem();
        erro.PropertyName.ShouldBe(nameof(ListarCasosRequest.ContaIdCrm));
        erro.ErrorMessage.ShouldBe("Informe um ID do Salesforce com 18 caracteres.");
    }

    [Fact]
    public void DeveRecusarOStatus_QuandoPassarDe80Caracteres()
    {
        var resultado = _validator.Validate(new ListarCasosRequest(null, new string('a', 81), Autor));

        resultado.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(ListarCasosRequest.Status));
    }

    // As regras de página da lista de leads; 102 x 20 pula 2.020 registros.
    [Theory]
    [InlineData(0, 20, nameof(ListarCasosRequest.Pagina))]
    [InlineData(1, 0, nameof(ListarCasosRequest.TamanhoPagina))]
    [InlineData(1, 101, nameof(ListarCasosRequest.TamanhoPagina))]
    [InlineData(102, 20, nameof(ListarCasosRequest.Pagina))]
    public void DeveRecusarAPaginaOuOTamanho_QuandoSairDosLimites(int pagina, int tamanhoPagina, string campo)
    {
        var resultado = _validator.Validate(new ListarCasosRequest(null, null, Autor, pagina, tamanhoPagina));

        resultado.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(campo);
    }
}
