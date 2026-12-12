using IntegrationHub.Application.TransferObjects.Auditoria;
using IntegrationHub.Domain.Usuarios;

namespace IntegrationHub.Application.Commands.Usuarios.CriarUsuario;

public sealed record CriarUsuarioRequest(string Nome, string Sobrenome, string Email, PerfilUsuario Perfil, AutorDto Autor)
{
    // Nome, sobrenome e e-mail ficam fora do log que o Wolverine escreve quando a criação falha.
    public override string ToString() => $"{nameof(CriarUsuarioRequest)} {{ Perfil = {Perfil}, Autor = {Autor} }}";
}
