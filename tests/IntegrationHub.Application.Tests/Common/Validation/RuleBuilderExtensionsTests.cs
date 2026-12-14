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

    // Os recusados são os que o Keycloak 26.8 devolveu com error-invalid-email: espaço, parte local acima de 64, pontos
    // seguidos ou nas pontas, e domínio inválido. Os aceitos o Keycloak também aceita.
    [Fact]
    public void DeveRecusarOQueOKeycloakRecusa_QuandoValidarOEmailDoUsuario()
    {
        var validator = new InlineValidator<PedidoExemplo>();
        validator.RuleFor(p => p.Email).EmailUsuario();
        string[] aceitos =
        [
            $"{new string('a', 64)}@exemplo.com", $"ana@{new string('d', 63)}.com", "ana+tag@exemplo.com", "Ana@Exemplo.COM",
            "ana-x@exemplo.com", "ana_x@exemplo.com", "ana'x@exemplo.com", "ana@exemplo-a.com", "ana@1exemplo.com", "ana@exemplo",
            $"{new string('a', 64)}@{new string('b', 63)}.{new string('c', 63)}.{new string('d', 61)}"
        ];
        string[] recusados =
        [
            "ana souza@exemplo.com", "ana@exem plo.com", "ana\tsouza@exemplo.com", $"{new string('a', 65)}@exemplo.com",
            "ana.verif@exemplo..com", "ana..verif@exemplo.com", ".ana@exemplo.com", "ana.@exemplo.com",
            "ana@-exemplo.com", "ana@exemplo-.com", "ana@exemplo.com.", "ana@.exemplo.com", $"ana@{new string('d', 64)}.com",
            "ana@exe_mplo.com", "ana(c)@exemplo.com", "ana@@exemplo.com", "ana,maria@exemplo.com", "ana<x@exemplo.com",
            "ana>x@exemplo.com", "ana;x@exemplo.com", "ana:x@exemplo.com", "ana[x@exemplo.com", "ana\\x@exemplo.com",
            "ana@exemplo.com\n"
        ];

        var resultadosAceitos = aceitos.Select(email => validator.Validate(new PedidoExemplo(Email: email))).ToList();
        var resultadosRecusados = recusados.Select(email => (Email: email, Resultado: validator.Validate(new PedidoExemplo(Email: email)))).ToList();

        resultadosAceitos.ShouldAllBe(resultado => resultado.IsValid);
        resultadosRecusados.Where(item => item.Resultado.Errors.Count != 1 || item.Resultado.Errors[0].ErrorMessage != "Informe um e-mail válido.")
            .Select(item => item.Email).ShouldBeEmpty();
    }
}
