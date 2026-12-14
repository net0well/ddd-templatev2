namespace IntegrationHub.Application.TransferObjects.Usuarios;

public sealed record UsuarioCriadoDto(string Id, string SenhaTemporaria, bool PerfilAtribuido)
{
    // A senha temporária nunca vai para log nem mensagem de erro.
    public override string ToString() => $"{nameof(UsuarioCriadoDto)} {{ Id = {Id}, PerfilAtribuido = {PerfilAtribuido} }}";
}
