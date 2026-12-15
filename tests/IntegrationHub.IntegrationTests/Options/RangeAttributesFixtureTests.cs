using IntegrationHub.Connectors.Salesforce.Options;
using IntegrationHub.Identity.Options;
using Shouldly;

namespace IntegrationHub.IntegrationTests.Options;

public sealed class RangeAttributesFixtureTests
{
    // Os hosts da Api validam as options do Keycloak e as do Salesforce.
    [Theory]
    [InlineData(typeof(KeycloakOptions))]
    [InlineData(typeof(SalesforceOptions))]
    public void DeveConverterOsLimitesDasOptionsAntesDosHosts_QuandoOsTestesComecarem(Type options)
    {
        var comLimitesEmTexto = RangeAttributesFixture.Listar(options.Assembly)
            .Where(atributo => atributo.OperandType != typeof(int) && atributo.OperandType != typeof(double))
            .ToList();

        comLimitesEmTexto.ShouldNotBeEmpty();
        comLimitesEmTexto.ShouldAllBe(atributo =>
            atributo.Minimum.GetType() == atributo.OperandType && atributo.Maximum.GetType() == atributo.OperandType);
    }
}
