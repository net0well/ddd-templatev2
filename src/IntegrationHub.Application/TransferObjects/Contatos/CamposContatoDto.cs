namespace IntegrationHub.Application.TransferObjects.Contatos;

// Campo nulo não muda no CRM.
public sealed record CamposContatoDto(string? Email, string? Telefone, string? Cargo)
{
    // E-mail, telefone e cargo são dados pessoais: nunca vão para o log.
    public override string ToString() => $"{nameof(CamposContatoDto)} {{ }}";
}
