using FluentValidation;
using IntegrationHub.Application.Common.Validation;
using IntegrationHub.Application.Tests.Common.Validation.Exemplos;

namespace IntegrationHub.Application.Tests.Common.Validation;

public sealed class RuleBuilderExtensionsTests
{
    private const string MensagemIdCrm = "Informe um ID do Salesforce com 18 caracteres.";
    private const string MensagemLimiteDoCrm = "Use filtros para ir além dos 2.000 primeiros registros.";

    [Fact]
    public void DeveRecusarComAMensagemCerta_QuandoOIdCrmNaoTiver18Alfanumericos()
    {
        var validator = new InlineValidator<PedidoExemplo>();
        validator.RuleFor(p => p.IdCrm).IdCrm();

        var valido = validator.Validate(new PedidoExemplo(IdCrm: "001Xx000003DGb2AAG"));
        var recusados = new[] { "001Xx000003DGb2", "001Xx000003DGb2AAGX", "001Xx000003DGb2AA-", "001Xx000003DGb2AA ", "" }
            .Select(idCrm => validator.Validate(new PedidoExemplo(IdCrm: idCrm)))
            .ToList();

        valido.IsValid.ShouldBeTrue();
        recusados.ShouldAllBe(resultado =>
            resultado.Errors.Count == 1 && resultado.Errors[0].ErrorMessage == MensagemIdCrm);
    }

    [Fact]
    public void DeveAceitarNaoInformadoERecusarVazioNaETamanho_QuandoValidarTextoAlteravel()
    {
        var validator = new InlineValidator<PedidoExemplo>();
        validator.RuleFor(p => p.Texto).TextoAlteravel(10);

        var aceitos = new[] { null, "Acme", "1234567890" }
            .Select(texto => validator.Validate(new PedidoExemplo(Texto: texto)))
            .ToList();
        var recusados = new[] { "", "   ", "#N/A", " #n/a ", "12345678901" }
            .Select(texto => validator.Validate(new PedidoExemplo(Texto: texto)))
            .ToList();

        aceitos.ShouldAllBe(resultado => resultado.IsValid);
        recusados.ShouldAllBe(resultado => !resultado.IsValid);
    }

    [Fact]
    public void DeveRecusarComAMensagemCerta_QuandoPassarDe2000Registros()
    {
        var validator = new InlineValidator<PedidoExemplo>();
        validator.RuleFor(p => p.Pagina).PaginaDentroDoLimiteDoCrm(p => p.TamanhoPagina);

        var noLimite = validator.Validate(new PedidoExemplo(Pagina: 21, TamanhoPagina: 100));
        var acimaDoLimite = validator.Validate(new PedidoExemplo(Pagina: 22, TamanhoPagina: 100));
        var muitoAcimaDoLimite = validator.Validate(new PedidoExemplo(Pagina: int.MaxValue, TamanhoPagina: 100));

        noLimite.IsValid.ShouldBeTrue();
        acimaDoLimite.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(MensagemLimiteDoCrm);
        muitoAcimaDoLimite.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(MensagemLimiteDoCrm);
    }
}
