using IntegrationHub.Web.Options;
using Shouldly;

namespace IntegrationHub.Web.Tests.Options;

public sealed class RangeAttributesFixtureTests
{
    [Fact]
    public void DeveConverterOsLimitesDasOptionsAntesDosHosts_QuandoOsTestesComecarem()
    {
        var comLimitesEmTexto = RangeAttributesFixture.Listar(typeof(StatusOptions).Assembly)
            .Where(atributo => atributo.OperandType != typeof(int) && atributo.OperandType != typeof(double))
            .ToList();

        comLimitesEmTexto.ShouldNotBeEmpty();
        comLimitesEmTexto.ShouldAllBe(atributo =>
            atributo.Minimum.GetType() == atributo.OperandType && atributo.Maximum.GetType() == atributo.OperandType);
    }
}
