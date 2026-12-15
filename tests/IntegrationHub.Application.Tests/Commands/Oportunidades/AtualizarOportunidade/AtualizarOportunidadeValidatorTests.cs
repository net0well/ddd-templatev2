using System.Globalization;
using IntegrationHub.Application.Commands.Oportunidades.AtualizarOportunidade;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Tests.Commands.Oportunidades.AtualizarOportunidade;

public sealed class AtualizarOportunidadeValidatorTests
{
    private const string IdCrm = "006gL00000aqXzJQAU";

    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste");

    private readonly AtualizarOportunidadeValidator _validator = new();

    [Theory]
    [InlineData("0")]
    [InlineData("10.12")]
    [InlineData("10.120")]
    [InlineData("123456789012345.99")]
    public void DeveAceitarOValor_QuandoNaoForNegativoETiverAteDuasCasas(string valor)
    {
        var resultado = _validator.Validate(new AtualizarOportunidadeRequest(IdCrm, null, Decimal(valor), null, Autor));

        resultado.IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData("-0.01")]
    [InlineData("10.123")]
    public void DeveRecusarNoCampoValor_QuandoForNegativoOuTiverMaisDeDuasCasas(string valor)
    {
        var resultado = _validator.Validate(new AtualizarOportunidadeRequest(IdCrm, null, Decimal(valor), null, Autor));

        resultado.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(AtualizarOportunidadeRequest.Valor));
    }

    [Fact]
    public void DeveExplicarAsCasasDecimais_QuandoOValorTiverTresCasas()
    {
        var resultado = _validator.Validate(new AtualizarOportunidadeRequest(IdCrm, null, 10.123m, null, Autor));

        resultado.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("'Valor' aceita no máximo 2 casas decimais.");
    }

    [Fact]
    public void DeveAceitarAEtapaCom255ERecusarCom256_QuandoValidarOTamanho()
    {
        var com255 = _validator.Validate(new AtualizarOportunidadeRequest(IdCrm, new string('e', 255), null, null, Autor));
        var com256 = _validator.Validate(new AtualizarOportunidadeRequest(IdCrm, new string('e', 256), null, null, Autor));

        com255.IsValid.ShouldBeTrue();
        var erro = com256.Errors.ShouldHaveSingleItem();
        erro.PropertyName.ShouldBe(nameof(AtualizarOportunidadeRequest.Etapa));
        erro.ErrorCode.ShouldBe("MaximumLengthValidator");
    }

    [Fact]
    public void DeveRecusarAEtapaComAMensagem_QuandoForVaziaOuNA()
    {
        var vazia = _validator.Validate(new AtualizarOportunidadeRequest(IdCrm, "  ", null, null, Autor));
        var na = _validator.Validate(new AtualizarOportunidadeRequest(IdCrm, "#N/A", null, null, Autor));

        vazia.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("'Etapa' não pode ficar vazio.");
        na.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("'Etapa' não aceita o valor #N/A.");
    }

    [Fact]
    public void DeveAceitarSoADataDeFechamento_QuandoForOUnicoCampo()
    {
        var resultado = _validator.Validate(new AtualizarOportunidadeRequest(IdCrm, null, null, new DateOnly(2027, 1, 5), Autor));

        resultado.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void DeveRecusarComAMensagem_QuandoNenhumCampoForInformado()
    {
        var resultado = _validator.Validate(new AtualizarOportunidadeRequest(IdCrm, null, null, null, Autor));

        resultado.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("Informe pelo menos um campo para atualizar.");
    }

    [Fact]
    public void DeveRecusarNoCampoIdCrm_QuandoOIdCrmTiverSimbolo()
    {
        var resultado = _validator.Validate(new AtualizarOportunidadeRequest("006gL00000aqXzJQA-", "Prospecting", null, null, Autor));

        var erro = resultado.Errors.ShouldHaveSingleItem();
        erro.PropertyName.ShouldBe(nameof(AtualizarOportunidadeRequest.IdCrm));
        erro.ErrorMessage.ShouldBe("Informe um ID do Salesforce com 18 caracteres.");
    }

    private static decimal Decimal(string valor) => decimal.Parse(valor, CultureInfo.InvariantCulture);
}
