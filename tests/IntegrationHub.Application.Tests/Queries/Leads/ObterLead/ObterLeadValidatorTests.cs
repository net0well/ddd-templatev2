using IntegrationHub.Application.Queries.Leads.ObterLead;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Tests.Queries.Leads.ObterLead;

public sealed class ObterLeadValidatorTests
{
    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Analista Teste");

    private readonly ObterLeadValidator _validator = new();

    [Fact]
    public void DeveAceitar_QuandoOIdCrmTiver18LetrasOuDigitos()
    {
        var resultado = _validator.Validate(new ObterLeadRequest("00QgL00000m8lSjUAI", Autor));

        resultado.IsValid.ShouldBeTrue();
    }

    // A forma curta do Salesforce (15 caracteres), um a mais e um símbolo no lugar de um dígito.
    [Theory]
    [InlineData("")]
    [InlineData("00QgL00000m8lSj")]
    [InlineData("00QgL00000m8lSjUAIX")]
    [InlineData("00QgL00000m8lSjUA-")]
    public void DeveRecusarComAMensagemNoCampo_QuandoOIdCrmEstiverForaDoFormato(string idCrm)
    {
        var resultado = _validator.Validate(new ObterLeadRequest(idCrm, Autor));

        var erro = resultado.Errors.ShouldHaveSingleItem();
        erro.PropertyName.ShouldBe(nameof(ObterLeadRequest.IdCrm));
        erro.ErrorMessage.ShouldBe("Informe um ID do Salesforce com 18 caracteres.");
    }
}
