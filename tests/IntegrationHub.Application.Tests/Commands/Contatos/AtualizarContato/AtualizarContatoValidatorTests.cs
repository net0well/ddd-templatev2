using IntegrationHub.Application.Commands.Contatos.AtualizarContato;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Tests.Commands.Contatos.AtualizarContato;

public sealed class AtualizarContatoValidatorTests
{
    private const string IdCrm = "003gL00001nina0AAA";

    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste");
    // 64 + 1 + 11 + 4 = 80 caracteres; com um "b" a mais, 81.
    private static readonly string Email80 = $"{new string('a', 64)}@{new string('b', 11)}.com";
    private static readonly string Email81 = $"{new string('a', 64)}@{new string('b', 12)}.com";

    private readonly AtualizarContatoValidator _validator = new();

    [Fact]
    public void DeveAceitar_QuandoOsCamposEstiveremNoTamanhoExato()
    {
        AtualizarContatoRequest[] aceitos =
        [
            new(IdCrm, "nina.ficticia@example.com", null, null, Autor),
            new(IdCrm, null, "+55 11 5555-0200", null, Autor),
            new(IdCrm, null, null, "Compradora", Autor),
            new(IdCrm, Email80, new string('1', 40), new string('c', 128), Autor),
        ];

        Email80.Length.ShouldBe(80);
        aceitos.Select(request => _validator.Validate(request)).ShouldAllBe(resultado => resultado.IsValid);
    }

    [Fact]
    public void DeveRecusarComAMensagem_QuandoNenhumCampoForInformado()
    {
        var resultado = _validator.Validate(new AtualizarContatoRequest(IdCrm, null, null, null, Autor));

        resultado.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("Informe pelo menos um campo para atualizar.");
    }

    [Theory]
    [InlineData("nina.example.com")]
    [InlineData("nina@")]
    [InlineData("nina ficticia@example.com")]
    public void DeveRecusarNoCampoEmail_QuandoOEmailForInvalido(string email)
    {
        var resultado = _validator.Validate(new AtualizarContatoRequest(IdCrm, email, null, null, Autor));

        var erro = resultado.Errors.ShouldHaveSingleItem();
        erro.PropertyName.ShouldBe(nameof(AtualizarContatoRequest.Email));
        erro.ErrorMessage.ShouldBe("Informe um e-mail válido.");
    }

    [Fact]
    public void DeveRecusarNoCampo_QuandoOTextoPassarDoTamanho()
    {
        var email = _validator.Validate(new AtualizarContatoRequest(IdCrm, Email81, null, null, Autor));
        var telefone = _validator.Validate(new AtualizarContatoRequest(IdCrm, null, new string('1', 41), null, Autor));
        var cargo = _validator.Validate(new AtualizarContatoRequest(IdCrm, null, null, new string('c', 129), Autor));

        Email81.Length.ShouldBe(81);
        email.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(AtualizarContatoRequest.Email));
        email.Errors[0].ErrorCode.ShouldBe("MaximumLengthValidator");
        telefone.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(AtualizarContatoRequest.Telefone));
        telefone.Errors[0].ErrorCode.ShouldBe("MaximumLengthValidator");
        cargo.Errors.ShouldHaveSingleItem().PropertyName.ShouldBe(nameof(AtualizarContatoRequest.Cargo));
        cargo.Errors[0].ErrorCode.ShouldBe("MaximumLengthValidator");
    }

    [Fact]
    public void DeveRecusarNoCampoComAMensagem_QuandoOTextoForVazioOuNA()
    {
        var email = _validator.Validate(new AtualizarContatoRequest(IdCrm, " ", null, null, Autor));
        var telefone = _validator.Validate(new AtualizarContatoRequest(IdCrm, null, "#N/A", null, Autor));
        var cargo = _validator.Validate(new AtualizarContatoRequest(IdCrm, null, null, "", Autor));

        email.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("'Email' não pode ficar vazio.");
        telefone.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("'Telefone' não aceita o valor #N/A.");
        cargo.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("'Cargo' não pode ficar vazio.");
    }

    [Fact]
    public void DeveRecusarNoCampoIdCrm_QuandoOIdCrmTiverOs15CaracteresDaFormaCurta()
    {
        var resultado = _validator.Validate(new AtualizarContatoRequest("003gL00001nina0", null, null, "Compradora", Autor));

        var erro = resultado.Errors.ShouldHaveSingleItem();
        erro.PropertyName.ShouldBe(nameof(AtualizarContatoRequest.IdCrm));
        erro.ErrorMessage.ShouldBe("Informe um ID do Salesforce com 18 caracteres.");
    }
}
