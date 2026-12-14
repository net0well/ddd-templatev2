using IntegrationHub.Application.Commands.Usuarios.EditarUsuario;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Tests.Commands.Usuarios.EditarUsuario;

// Os limites de nome e e-mail são os mesmos do criar (CriarUsuarioValidatorTests); aqui, que cada campo tem a regra.
public sealed class EditarUsuarioValidatorTests
{
    private static readonly EditarUsuarioRequest Valido = new(
        "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77", "Ana", "Teste", "ana.teste@exemplo.com", new AutorDto("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste"));

    private readonly EditarUsuarioValidator _validator = new();

    [Fact]
    public void DeveAceitar_QuandoEstiverNosLimites()
    {
        var resultado = _validator.Validate(Valido with { Nome = new string('a', 100), Sobrenome = new string('b', 100) });

        resultado.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void DeveRecusarCadaCampo_QuandoEstiverForaDaRegra()
    {
        (EditarUsuarioRequest Request, string Campo, string Codigo)[] casos =
        [
            (Valido with { Id = "admin.teste" }, nameof(EditarUsuarioRequest.Id), "PredicateValidator"),
            (Valido with { Nome = "" }, nameof(EditarUsuarioRequest.Nome), "NotEmptyValidator"),
            (Valido with { Nome = "Ana<b>" }, nameof(EditarUsuarioRequest.Nome), "PredicateValidator"),
            (Valido with { Sobrenome = new string('b', 101) }, nameof(EditarUsuarioRequest.Sobrenome), "MaximumLengthValidator"),
            (Valido with { Email = "ana.teste.exemplo.com" }, nameof(EditarUsuarioRequest.Email), "EmailValidator"),
        ];

        foreach (var (request, campo, codigo) in casos)
        {
            var erro = _validator.Validate(request).Errors.ShouldHaveSingleItem();
            erro.PropertyName.ShouldBe(campo);
            erro.ErrorCode.ShouldBe(codigo);
        }
    }
}
