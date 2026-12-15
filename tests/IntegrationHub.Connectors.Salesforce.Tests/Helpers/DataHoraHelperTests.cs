using IntegrationHub.Connectors.Salesforce.Helpers;

namespace IntegrationHub.Connectors.Salesforce.Tests.Helpers;

public sealed class DataHoraHelperTests
{
    // Formato gravado na org de dev: o offset vem sem dois-pontos, e o System.Text.Json não o lê.
    [Fact]
    public void DeveLerOOffsetSemDoisPontos_QuandoConverterADataDoSalesforce()
    {
        var data = DataHoraHelper.Converter("2026-12-09T16:21:33.000+0000");

        data.ShouldBe(new DateTimeOffset(2026, 12, 9, 16, 21, 33, TimeSpan.Zero));
        data!.Value.Offset.ShouldBe(TimeSpan.Zero);
        data.Value.ToString("o").ShouldBe("2026-12-09T16:21:33.0000000+00:00");
    }

    [Fact]
    public void DeveDevolverEmUtc_QuandoOOffsetNaoForZero()
    {
        var data = DataHoraHelper.Converter("2026-12-09T13:21:33.000-0300");

        data.ShouldBe(new DateTimeOffset(2026, 12, 9, 16, 21, 33, TimeSpan.Zero));
        data!.Value.Offset.ShouldBe(TimeSpan.Zero);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void DeveDevolverNulo_QuandoADataNaoVier(string? valor)
    {
        var data = DataHoraHelper.Converter(valor);

        data.ShouldBeNull();
    }
}
