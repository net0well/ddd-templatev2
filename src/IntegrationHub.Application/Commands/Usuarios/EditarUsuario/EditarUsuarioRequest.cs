using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Commands.Usuarios.EditarUsuario;

public sealed record EditarUsuarioRequest(string Id, string Nome, string Sobrenome, string Email, AutorDto Autor)
{
    // Nome, sobrenome e e-mail ficam fora do log que o Wolverine escreve quando a edição falha.
    public override string ToString() => $"{nameof(EditarUsuarioRequest)} {{ Id = {Id}, Autor = {Autor} }}";
}
