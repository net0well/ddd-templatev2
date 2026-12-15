namespace IntegrationHub.Application.TransferObjects.Casos;

// Sem a descrição do caso, que pode trazer dados pessoais.
public sealed record CasoDto(
    string IdCrm,
    string? Numero,
    string? Assunto,
    string? Status,
    string? Prioridade,
    string? Origem,
    string? ContaIdCrm,
    DateTimeOffset CriadoEm,
    DateTimeOffset? FechadoEm)
{
    // O assunto pode trazer dados pessoais: o texto leva só o id.
    public override string ToString() => $"{nameof(CasoDto)} {{ IdCrm = {IdCrm} }}";
}
