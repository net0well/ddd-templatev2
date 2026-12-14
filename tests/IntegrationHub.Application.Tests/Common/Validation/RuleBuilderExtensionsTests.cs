using FluentValidation;
using IntegrationHub.Application.Common.Validation;
using IntegrationHub.Application.Tests.Common.Validation.Exemplos;

namespace IntegrationHub.Application.Tests.Common.Validation;

public sealed class RuleBuilderExtensionsTests
{
    private const string MensagemIdCrm = "Informe um ID do Salesforce com 18 caracteres.";
    private const string MensagemVazio = "'Texto' não pode ficar vazio.";
    private const string MensagemNA = "'Texto' não aceita o valor #N/A.";
    private const string MensagemEmail = "Informe um e-mail válido.";
    private const string MensagemLimiteDoCrm = "Use filtros para ir além dos 2.000 primeiros registros.";
    private const string CodigoTamanho = "MaximumLengthValidator";

    [Fact]
    public void DeveAceitar18LetrasOuDigitosERecusarOResto_QuandoValidarOIdCrm()
    {
        var validator = new InlineValidator<PedidoExemplo>();
        validator.RuleFor(p => p.IdCrm).IdCrm();

        var aceitos = new[] { "001Xx000003DGb2AAG", "123456789012345678", "ABCDEFGHIJKLMNOPQR", "abcdefghijklmnopqr" }
            .Select(idCrm => validator.Validate(new PedidoExemplo(IdCrm: idCrm)))
            .ToList();
        // 15 (a forma curta), 17 e 19 caracteres; 18 com letra acentuada, com espaço e com símbolo; vazio.
        var recusados = new[]
            {
                "001Xx000003DGb2", "001Xx000003DGb2AA", "001Xx000003DGb2AAGX", "001Xx000003DGb2AAÁ", "001Xx000003DGb2AA ",
                " 01Xx000003DGb2AAG", "001Xx000003DGb2AA-", "001Xx000003DGb2AA'", ""
            }
            .Select(idCrm => validator.Validate(new PedidoExemplo(IdCrm: idCrm)))
            .ToList();

        aceitos.ShouldAllBe(resultado => resultado.IsValid);
        recusados.ShouldAllBe(resultado =>
            resultado.Errors.Count == 1 && resultado.Errors[0].ErrorMessage == MensagemIdCrm && resultado.Errors[0].PropertyName == "IdCrm");
    }

    [Fact]
    public void DeveAceitarNuloEOTamanhoExatoERecusarComUmaMensagemSo_QuandoValidarTextoAlteravel()
    {
        var validator = new InlineValidator<PedidoExemplo>();
        validator.RuleFor(p => p.Texto).TextoAlteravel(10);

        var aceitos = new[] { null, "Acme", "1234567890", "N/A", "#N/A Ltda" }
            .Select(texto => validator.Validate(new PedidoExemplo(Texto: texto)))
            .ToList();
        // Os de 11 caracteres também passam do tamanho: a primeira regra quebrada é a única mensagem do campo.
        var recusados = new (string Texto, string Mensagem)[]
            {
                ("", MensagemVazio), ("   ", MensagemVazio), (new string(' ', 11), MensagemVazio),
                ("#N/A", MensagemNA), ("#n/a", MensagemNA), (" #N/A ", MensagemNA), ("  #N/A     ", MensagemNA)
            }
            .Select(item => (item.Mensagem, Resultado: validator.Validate(new PedidoExemplo(Texto: item.Texto))))
            .ToList();
        var acimaDoTamanho = validator.Validate(new PedidoExemplo(Texto: "12345678901"));

        aceitos.ShouldAllBe(resultado => resultado.IsValid);
        recusados.ShouldAllBe(item => item.Resultado.Errors.Count == 1 && item.Resultado.Errors[0].ErrorMessage == item.Mensagem);
        acimaDoTamanho.Errors.ShouldHaveSingleItem().ErrorCode.ShouldBe(CodigoTamanho);
    }

    [Fact]
    public void DeveRecusarSemArrobaEAcimaDe80_QuandoValidarEmailAlteravel()
    {
        var validator = new InlineValidator<PedidoExemplo>();
        validator.RuleFor(p => p.Texto).EmailAlteravel();
        var com80 = $"{new string('a', 64)}@{new string('b', 11)}.com";
        var com81 = $"{new string('a', 64)}@{new string('b', 12)}.com";

        var aceitos = new[] { null, "ana@exemplo.com", com80 }
            .Select(email => validator.Validate(new PedidoExemplo(Texto: email)))
            .ToList();
        var semArroba = validator.Validate(new PedidoExemplo(Texto: "ana.exemplo.com"));
        var acimaDoTamanho = validator.Validate(new PedidoExemplo(Texto: com81));
        var vazio = validator.Validate(new PedidoExemplo(Texto: " "));
        var na = validator.Validate(new PedidoExemplo(Texto: "#N/A"));

        com80.Length.ShouldBe(80);
        com81.Length.ShouldBe(81);
        aceitos.ShouldAllBe(resultado => resultado.IsValid);
        semArroba.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(MensagemEmail);
        acimaDoTamanho.Errors.ShouldHaveSingleItem().ErrorCode.ShouldBe(CodigoTamanho);
        vazio.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(MensagemVazio);
        na.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(MensagemNA);
    }

    [Fact]
    public void DeveAceitarAte2000PuladosERecusarSemEstouro_QuandoValidarAPaginaNoLimiteDoCrm()
    {
        var validator = new InlineValidator<PedidoExemplo>();
        validator.RuleFor(p => p.Pagina).PaginaDentroDoLimiteDoCrm(p => p.TamanhoPagina);

        var noLimite = validator.Validate(new PedidoExemplo(Pagina: 101, TamanhoPagina: 20));
        var acimaDoLimite = validator.Validate(new PedidoExemplo(Pagina: 102, TamanhoPagina: 20));
        var muitoAcimaDoLimite = validator.Validate(new PedidoExemplo(Pagina: int.MaxValue, TamanhoPagina: 20));

        noLimite.IsValid.ShouldBeTrue();
        new[] { acimaDoLimite, muitoAcimaDoLimite }.ShouldAllBe(resultado =>
            resultado.Errors.Count == 1 && resultado.Errors[0].ErrorMessage == MensagemLimiteDoCrm && resultado.Errors[0].PropertyName == "Pagina");
    }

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
