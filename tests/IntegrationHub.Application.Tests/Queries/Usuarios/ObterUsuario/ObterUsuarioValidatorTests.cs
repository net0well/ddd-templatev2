using IntegrationHub.Application.Queries.Usuarios.ObterUsuario;

namespace IntegrationHub.Application.Tests.Queries.Usuarios.ObterUsuario;

public sealed class ObterUsuarioValidatorTests
{
    private const string MensagemIdUsuario = "Informe um id de usuário válido.";

    private readonly ObterUsuarioValidator _validator = new();

    [Fact]
    public void DeveAceitar_QuandoOIdForUmGuidComHifens()
    {
        var resultado = _validator.Validate(new ObterUsuarioRequest("0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77"));

        resultado.IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("admin.teste")]
    [InlineData("0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a7")]
    [InlineData("0b9c2f4e5d1a4c7e9a3b2e8f6d1c4a77")]
    [InlineData("{0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77}")]
    [InlineData(" 0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77")]
    [InlineData("../0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77")]
    public void DeveRecusarComAMensagemCerta_QuandoOIdEstiverForaDoFormato(string id)
    {
        var resultado = _validator.Validate(new ObterUsuarioRequest(id));

        var erro = resultado.Errors.ShouldHaveSingleItem();
        erro.PropertyName.ShouldBe(nameof(ObterUsuarioRequest.Id));
        erro.ErrorMessage.ShouldBe(MensagemIdUsuario);
    }
}
