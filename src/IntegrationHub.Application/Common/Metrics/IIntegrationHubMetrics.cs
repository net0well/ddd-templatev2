namespace IntegrationHub.Application.Common.Metrics;

public interface IIntegrationHubMetrics
{
    void RegistrarTokenSalesforce();

    void RegistrarUsoApiSalesforce(long usada, long limite);
}
