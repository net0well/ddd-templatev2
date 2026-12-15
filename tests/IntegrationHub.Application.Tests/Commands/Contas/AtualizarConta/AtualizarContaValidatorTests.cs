using IntegrationHub.Application.Commands.Contas.AtualizarConta;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Tests.Commands.Contas.AtualizarConta;

public sealed class AtualizarContaValidatorTests
{
    private const string IdCrm = "001gL00002IDMCDQA5";
    private const string NenhumCampo = "Informe pelo menos um campo para atualizar.";

    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste");
    private static readonly AtualizarContaRequest SoNome = new(IdCrm, "Acme", null, null, null, Autor);

    private readonly AtualizarContaValidator _validator = new();

    [Fact]
    public void DeveAceitar_QuandoOsCamposEstiveremNoTamanhoExato()
    {
        AtualizarContaRequest[] aceitos =
        [
            SoNome,
            new(IdCrm, null, "+55 11 5555-0100", null, null, Autor),
            new(IdCrm, null, null, "https://acme.example.com", null, Autor),
            new(IdCrm, null, null, null, "Technology", Autor),
            new(IdCrm, new string('n', 255), new string('1', 40), new string('s', 255), new string('t', 255), Autor),
        ];

        aceitos.Select(request => _validator.Validate(request)).ShouldAllBe(resultado => resultado.IsValid);
    }

    [Fact]
    public void DeveRecusarComAMensagem_QuandoNenhumCampoForInformado()
    {
        var resultado = _validator.Validate(new AtualizarContaRequest(IdCrm, null, null, null, null, Autor));

        resultado.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(NenhumCampo);
    }

    [Theory]
    [InlineData("001gL00002IDMCD")]
    [InlineData("001gL00002IDMCDQA")]
    [InlineData("001gL00002IDMCDQA5X")]
    [InlineData("001gL00002IDMCDQA'")]
    public void DeveRecusarNoCampoIdCrm_QuandoOIdCrmNaoTiver18LetrasOuDigitos(string idCrm)
    {
        var resultado = _validator.Validate(SoNome with { IdCrm = idCrm });

        var erro = resultado.Errors.ShouldHaveSingleItem();
        erro.PropertyName.ShouldBe(nameof(AtualizarContaRequest.IdCrm));
        erro.ErrorMessage.ShouldBe("Informe um ID do Salesforce com 18 caracteres.");
    }

    [Theory]
    [InlineData(nameof(AtualizarContaRequest.Nome), 256)]
    [InlineData(nameof(AtualizarContaRequest.Telefone), 41)]
    [InlineData(nameof(AtualizarContaRequest.Site), 256)]
    [InlineData(nameof(AtualizarContaRequest.Setor), 256)]
    public void DeveRecusarNoCampo_QuandoOTextoPassarDoTamanho(string campo, int tamanho)
    {
        var resultado = _validator.Validate(ComCampo(campo, new string('x', tamanho)));

        var erro = resultado.Errors.ShouldHaveSingleItem();
        erro.PropertyName.ShouldBe(campo);
        erro.ErrorCode.ShouldBe("MaximumLengthValidator");
    }

    [Theory]
    [InlineData(nameof(AtualizarContaRequest.Nome), "", "'Nome' não pode ficar vazio.")]
    [InlineData(nameof(AtualizarContaRequest.Telefone), "   ", "'Telefone' não pode ficar vazio.")]
    [InlineData(nameof(AtualizarContaRequest.Site), "#N/A", "'Site' não aceita o valor #N/A.")]
    [InlineData(nameof(AtualizarContaRequest.Setor), " #n/a ", "'Setor' não aceita o valor #N/A.")]
    public void DeveRecusarNoCampoComAMensagem_QuandoOTextoForVazioOuNA(string campo, string valor, string mensagem)
    {
        var resultado = _validator.Validate(ComCampo(campo, valor));

        var erro = resultado.Errors.ShouldHaveSingleItem();
        erro.PropertyName.ShouldBe(campo);
        erro.ErrorMessage.ShouldBe(mensagem);
    }

    private static AtualizarContaRequest ComCampo(string campo, string valor) => campo switch
    {
        nameof(AtualizarContaRequest.Nome) => new(IdCrm, valor, null, null, null, Autor),
        nameof(AtualizarContaRequest.Telefone) => new(IdCrm, null, valor, null, null, Autor),
        nameof(AtualizarContaRequest.Site) => new(IdCrm, null, null, valor, null, Autor),
        _ => new(IdCrm, null, null, null, valor, Autor),
    };
}
