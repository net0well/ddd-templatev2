namespace IntegrationHub.Application.TransferObjects.Leads;

public sealed record LeadDto(
    string IdCrm,
    string? Nome,
    string? Empresa,
    string? Email,
    string? Telefone,
    string? Status,
    string? Origem,
    DateTimeOffset CriadoEm)
{
    // Nome, empresa, e-mail e telefone são dados pessoais: o texto leva só o id.
    public override string ToString() => $"{nameof(LeadDto)} {{ IdCrm = {IdCrm} }}";
}
