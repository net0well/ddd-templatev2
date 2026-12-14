namespace IntegrationHub.Application.TransferObjects.Auditoria;

// Quem fez a ação: o sub e o nome do token; na subida da Api, sem id.
public sealed record AutorDto(string? Id, string Nome)
{
    // O nome nunca vai para log nem mensagem de erro, nem dentro da mensagem que o Wolverine registra.
    public override string ToString() => $"{nameof(AutorDto)} {{ Id = {Id} }}";
}
