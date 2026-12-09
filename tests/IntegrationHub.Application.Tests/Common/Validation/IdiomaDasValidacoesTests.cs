using System.Globalization;
using FluentValidation;
using IntegrationHub.Application.Tests.Common.Validation.Exemplos;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.Application.Tests.Common.Validation;

public sealed class IdiomaDasValidacoesTests
{
    [Fact]
    public void DeveResponderEmPortugues_QuandoUmaValidacaoPadraoFalhar()
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        new ServiceCollection().AddApplication(new ConfigurationBuilder().Build());
        var validator = new InlineValidator<PedidoExemplo>();
        validator.RuleFor(p => p.Texto).NotEmpty();

        var resultado = validator.Validate(new PedidoExemplo(Texto: null));

        resultado.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe("'Texto' deve ser informado.");
    }
}
