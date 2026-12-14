namespace IntegrationHub.Application.TransferObjects.Contas;

// Campo nulo não muda no CRM.
public sealed record CamposContaDto(string? Nome, string? Telefone, string? Site, string? Setor)
{
    // Os valores enviados ao CRM nunca vão para o log.
    public override string ToString() => $"{nameof(CamposContaDto)} {{ }}";
}
