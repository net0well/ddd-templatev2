namespace IntegrationHub.Application.TransferObjects.Oportunidades;

// Campo nulo não muda no CRM.
public sealed record CamposOportunidadeDto(string? Etapa, decimal? Valor, DateOnly? DataFechamento)
{
    // Os valores enviados ao CRM nunca vão para o log.
    public override string ToString() => $"{nameof(CamposOportunidadeDto)} {{ }}";
}
