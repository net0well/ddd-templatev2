using IntegrationHub.Application.Commands.Usuarios.ReativarUsuario;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Tests.Commands.Usuarios.ReativarUsuario;

public sealed class ReativarUsuarioValidatorTests
{
    private static readonly AutorDto Autor = new("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste");

    private readonly ReativarUsuarioValidator _validator = new();

    [Fact]
    public void DeveAceitarSoOIdNoFormato_QuandoValidar()
    {
        var valido = _validator.Validate(new ReativarUsuarioRequest("0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77", Autor));
        var invalido = _validator.Validate(new ReativarUsuarioRequest("admin.teste", Autor));

        valido.IsValid.ShouldBeTrue();
        var erro = invalido.Errors.ShouldHaveSingleItem();
        erro.PropertyName.ShouldBe(nameof(ReativarUsuarioRequest.Id));
        erro.ErrorMessage.ShouldBe("Informe um id de usuário válido.");
    }
}
