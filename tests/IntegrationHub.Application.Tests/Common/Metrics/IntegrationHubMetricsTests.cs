using System.Diagnostics.Metrics;
using IntegrationHub.Application.Common.Metrics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;

namespace IntegrationHub.Application.Tests.Common.Metrics;

public sealed class IntegrationHubMetricsTests
{
    [Fact]
    public void DeveSomarUmPorChamada_QuandoRegistrarUmTokenDoSalesforce()
    {
        using var servicos = CriarServicos();
        using var tokens = Coletor(servicos, "integrationhub.salesforce.tokens");
        var metricas = servicos.GetRequiredService<IIntegrationHubMetrics>();

        metricas.RegistrarTokenSalesforce();
        metricas.RegistrarTokenSalesforce();
        metricas.RegistrarTokenSalesforce();

        tokens.GetMeasurementSnapshot().Select(medida => medida.Value).ShouldBe([1L, 1L, 1L]);
        tokens.GetMeasurementSnapshot().Sum(medida => medida.Value).ShouldBe(3L);
    }

    [Fact]
    public void DeveGuardarOUltimoValorDeCadaGauge_QuandoRegistrarOUsoDaApiDoSalesforce()
    {
        using var servicos = CriarServicos();
        using var usada = Coletor(servicos, "integrationhub.salesforce.api_usada");
        using var limite = Coletor(servicos, "integrationhub.salesforce.api_limite");
        var metricas = servicos.GetRequiredService<IIntegrationHubMetrics>();

        metricas.RegistrarUsoApiSalesforce(26, 15000);
        metricas.RegistrarUsoApiSalesforce(18, 20000);

        usada.LastMeasurement.ShouldNotBeNull().Value.ShouldBe(18L);
        limite.LastMeasurement.ShouldNotBeNull().Value.ShouldBe(20000L);
        usada.GetMeasurementSnapshot().Select(medida => medida.Value).ShouldBe([26L, 18L]);
        limite.GetMeasurementSnapshot().Select(medida => medida.Value).ShouldBe([15000L, 20000L]);
    }

    // O registro pelo AddApplication, como na Api: a classe entra pela interface.
    private static ServiceProvider CriarServicos() =>
        new ServiceCollection().AddMetrics().AddApplication(new ConfigurationBuilder().Build()).BuildServiceProvider();

    private static MetricCollector<long> Coletor(ServiceProvider servicos, string instrumento) =>
        new(servicos.GetRequiredService<IMeterFactory>(), IntegrationHubMetrics.Nome, instrumento);
}
