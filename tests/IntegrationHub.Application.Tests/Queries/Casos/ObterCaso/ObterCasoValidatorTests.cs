using IntegrationHub.Application.Queries.Casos.ObterCaso;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Tests.Queries.Casos.ObterCaso;

public sealed class ObterCasoValidatorTests
{
    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Analista Teste");

    private readonly ObterCasoValidator _validator = new();

    [Fact]
    public void DeveAceitar_QuandoOIdCrmTiver18LetrasOuDigitos()
    {
        var resultado = _validator.Validate(new ObterCasoRequest("500gL00000Ab3CdQAJ", Autor));

        resultado.IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("500gL00000Ab3Cd")]
    [InlineData("500gL00000Ab3CdQAJX")]
    [InlineData("500gL00000Ab3Cd'AJ")]
    public void DeveRecusarComAMensagemNoCampo_QuandoOIdCrmEstiverForaDoFormato(string idCrm)
    {
        var resultado = _validator.Validate(new ObterCasoRequest(idCrm, Autor));

        var erro = resultado.Errors.ShouldHaveSingleItem();
        erro.PropertyName.ShouldBe(nameof(ObterCasoRequest.IdCrm));
        erro.ErrorMessage.ShouldBe("Informe um ID do Salesforce com 18 caracteres.");
    }
}
