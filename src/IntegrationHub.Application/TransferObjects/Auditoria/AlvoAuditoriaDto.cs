using IntegrationHub.Application.TransferObjects.Usuarios;

namespace IntegrationHub.Application.TransferObjects.Auditoria;

// O alvo como estava na hora da ação.
public sealed record AlvoAuditoriaDto(string? Id, string? Nome, string? Email)
{
    public static AlvoAuditoriaDto SoId(string id) => new(id, null, null);

    public static AlvoAuditoriaDto Usuario(UsuarioDto usuario)
    {
        var nomeCompleto = $"{usuario.Nome} {usuario.Sobrenome}".Trim();

        return new(usuario.Id, nomeCompleto.Length == 0 ? null : nomeCompleto, usuario.Email);
    }

    // Nome e e-mail nunca vão para log nem mensagem de erro, nem dentro da mensagem que o Wolverine registra.
    public override string ToString() => $"{nameof(AlvoAuditoriaDto)} {{ Id = {Id} }}";
}
