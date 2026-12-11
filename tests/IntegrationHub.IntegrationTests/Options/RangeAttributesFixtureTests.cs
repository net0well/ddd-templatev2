using IntegrationHub.Application.Common.Options;
using IntegrationHub.Identity.Options;
using Shouldly;

namespace IntegrationHub.IntegrationTests.Options;

public sealed class RangeAttributesFixtureTests
{
    [Fact]
    public void DeveConverterOsLimitesDasOptionsAntesDosHosts_QuandoOsTestesComecarem()
    {
        var comLimitesEmTexto = RangeAttributesFixture.Listar(typeof(SincronismoOptions).Assembly)
            .Concat(RangeAttributesFixture.Listar(typeof(KeycloakOptions).Assembly))
            .Where(atributo => atributo.OperandType != typeof(int) && atributo.OperandType != typeof(double))
            .ToList();

        comLimitesEmTexto.ShouldNotBeEmpty();
        comLimitesEmTexto.ShouldAllBe(atributo =>
            atributo.Minimum.GetType() == atributo.OperandType && atributo.Maximum.GetType() == atributo.OperandType);
    }
}
