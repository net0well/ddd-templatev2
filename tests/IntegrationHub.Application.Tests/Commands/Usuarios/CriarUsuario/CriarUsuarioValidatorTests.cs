using IntegrationHub.Application.Commands.Usuarios.CriarUsuario;
using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Usuarios;

namespace IntegrationHub.Application.Tests.Commands.Usuarios.CriarUsuario;

// O idioma das mensagens padrão é global no FluentValidation: os casos conferem a regra pelo código do erro.
public sealed class CriarUsuarioValidatorTests
{
    private const string Dominio = "@exemplo.com";

    private static readonly CriarUsuarioRequest Valido = new(
        "Ana", "Teste", "ana.teste@exemplo.com", PerfilUsuario.Analista, new AutorDto("6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f", "Admin Teste"));

    private readonly CriarUsuarioValidator _validator = new();

    [Fact]
    public void DeveAceitar_QuandoEstiverNosLimites()
    {
        CriarUsuarioRequest[] aceitos =
        [
            Valido,
            Valido with { Nome = new string('a', 100), Sobrenome = new string('b', 100) },
            // 254 caracteres no formato que o Keycloak aceita: parte local de 64 e rótulos do domínio de até 63.
            Valido with
            {
                Email = $"{new string('a', 64)}@{new string('b', 63)}.{new string('c', 63)}.{new string('d', 61)}",
                Perfil = PerfilUsuario.Administrador
            },
        ];

        aceitos.Select(request => _validator.Validate(request)).ShouldAllBe(resultado => resultado.IsValid);
    }

    [Fact]
    public void DeveRecusarONomeEOSobrenome_QuandoEstiveremVaziosOuPassaremDe100()
    {
        (string Texto, string Codigo)[] casos =
        [
            ("", "NotEmptyValidator"),
            ("   ", "NotEmptyValidator"),
            (new string('a', 101), "MaximumLengthValidator"),
        ];

        foreach (var (texto, codigo) in casos)
        {
            var nome = _validator.Validate(Valido with { Nome = texto });
            var sobrenome = _validator.Validate(Valido with { Sobrenome = texto });

            ErroUnico(nome, nameof(CriarUsuarioRequest.Nome)).ErrorCode.ShouldBe(codigo);
            ErroUnico(sobrenome, nameof(CriarUsuarioRequest.Sobrenome)).ErrorCode.ShouldBe(codigo);
        }
    }

    [Fact]
    public void DeveRecusarOEmail_QuandoEstiverVazioInvalidoOuPassarDe254()
    {
        var vazio = _validator.Validate(Valido with { Email = "" });
        var invalido = _validator.Validate(Valido with { Email = "ana.teste.exemplo.com" });
        var com255 = _validator.Validate(Valido with { Email = new string('a', 255 - Dominio.Length) + Dominio });

        ErroUnico(vazio, nameof(CriarUsuarioRequest.Email)).ErrorCode.ShouldBe("NotEmptyValidator");
        ErroUnico(invalido, nameof(CriarUsuarioRequest.Email)).ErrorCode.ShouldBe("EmailValidator");
        ErroUnico(com255, nameof(CriarUsuarioRequest.Email)).ErrorCode.ShouldBe("MaximumLengthValidator");
    }

    [Theory]
    [InlineData(PerfilUsuario.SemPerfil)]
    [InlineData((PerfilUsuario)99)]
    public void DeveRecusarOPerfil_QuandoNaoForAnalistaNemAdministrador(PerfilUsuario perfil)
    {
        var resultado = _validator.Validate(Valido with { Perfil = perfil });

        ErroUnico(resultado, nameof(CriarUsuarioRequest.Perfil)).ErrorMessage.ShouldBe("Escolha o perfil Analista ou Administrador.");
    }

    private static FluentValidation.Results.ValidationFailure ErroUnico(FluentValidation.Results.ValidationResult resultado, string campo)
    {
        var erro = resultado.Errors.ShouldHaveSingleItem();
        erro.PropertyName.ShouldBe(campo);

        return erro;
    }
}
