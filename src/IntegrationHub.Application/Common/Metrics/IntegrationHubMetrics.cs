using System.Diagnostics.Metrics;
using IntegrationHub.Application.Common.Lifetimes;
using IntegrationHub.Application.TransferObjects.Common;
using IntegrationHub.Domain.Auditoria;

namespace IntegrationHub.Application.Common.Metrics;

// As métricas próprias do hub, num Meter só, criado pelo IMeterFactory do host.
public sealed class IntegrationHubMetrics : IIntegrationHubMetrics, IInjectSingleton
{
    public const string Nome = "IntegrationHub";

    private readonly Counter<long> _tokensSalesforce;
    private readonly Gauge<long> _apiUsadaSalesforce;
    private readonly Gauge<long> _apiLimiteSalesforce;
    private readonly Counter<long> _atualizacoesImediatas;

    public IntegrationHubMetrics(IMeterFactory fabrica)
    {
        var meter = fabrica.Create(Nome);
        _tokensSalesforce = meter.CreateCounter<long>("integrationhub.salesforce.tokens");
        _apiUsadaSalesforce = meter.CreateGauge<long>("integrationhub.salesforce.api_usada");
        _apiLimiteSalesforce = meter.CreateGauge<long>("integrationhub.salesforce.api_limite");
        _atualizacoesImediatas = meter.CreateCounter<long>("integrationhub.atualizacoes_imediatas");
    }

    public void RegistrarTokenSalesforce() => _tokensSalesforce.Add(1);

    // O uso vem do cabeçalho Sforce-Limit-Info: chamadas usadas e o limite nas últimas 24 h.
    public void RegistrarUsoApiSalesforce(long usada, long limite)
    {
        _apiUsadaSalesforce.Record(usada);
        _apiLimiteSalesforce.Record(limite);
    }

    // Só as respostas do CRM contam: indisponibilidade e erro interno ficam de fora.
    public void RegistrarAtualizacaoImediata(ObjetoAuditoria objeto, ResultadoAtualizacaoRegistroDto resultado)
    {
        var situacao = !resultado.Encontrado ? "nao_encontrado" : resultado.Erro is null ? "atualizado" : "rejeitado";

        _atualizacoesImediatas.Add(1,
            new KeyValuePair<string, object?>("objeto", objeto.ToString().ToLowerInvariant()),
            new KeyValuePair<string, object?>("resultado", situacao));
    }
}
