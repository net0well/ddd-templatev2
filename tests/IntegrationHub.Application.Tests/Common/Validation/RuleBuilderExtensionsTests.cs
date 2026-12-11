using FluentValidation;
using IntegrationHub.Application.Common.Validation;
using IntegrationHub.Application.Tests.Common.Validation.Exemplos;

namespace IntegrationHub.Application.Tests.Common.Validation;

public sealed class RuleBuilderExtensionsTests
{
    // A lista conferida no Keycloak 26.8: sinais, controles do ASCII e quebras de linha do Unicode são recusados;
    // apóstrofo, hífen, ponto, acentos e o espaço sem quebra passam.
    [Fact]
    public void DeveRecusarSoOQueOKeycloakRecusa_QuandoValidarONomeDoUsuario()
    {
        const string mensagem = "'Nome' não aceita os caracteres ! \" # $ % & ( ) * / ; < = > ? [ \\ ] ^ { | } ~ §.";
        var validator = new InlineValidator<PedidoExemplo>();
        validator.RuleFor(p => p.Nome).NomeUsuario();

        var aceitos = new[] { "Ana", "Ana Maria", "D'Ávila", "Ana-Maria", "J. R. Conceição", "Ana_Maria", "O`Neil", "Ana+1", "Ana, Maria", "Ana:Maria", "ana@exemplo", "Ana\u00A0Maria", "Ana\u0080" }
            .Select(nome => validator.Validate(new PedidoExemplo(Nome: nome)))
            .ToList();
        var recusados = "!\"#$%&()*/;<=>?[\\]^{|}~§\u0000\t\n\r\u001F\u007F\u0085\u2028\u2029"
            .Select(caractere => validator.Validate(new PedidoExemplo(Nome: $"Ana{caractere}Maria")))
            .ToList();

        aceitos.ShouldAllBe(resultado => resultado.IsValid);
        recusados.ShouldAllBe(resultado => resultado.Errors.Count == 1 && resultado.Errors[0].ErrorMessage == mensagem);
    }
}
