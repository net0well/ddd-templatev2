namespace IntegrationHub.Application.TransferObjects.Usuarios;

public sealed record SenhaTemporariaDto(string SenhaTemporaria)
{
    // A senha temporária nunca vai para log nem mensagem de erro.
    public override string ToString() => $"{nameof(SenhaTemporariaDto)} {{ }}";
}
