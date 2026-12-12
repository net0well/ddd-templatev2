using IntegrationHub.Application.Common.Exceptions;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Usuarios;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Queries.Usuarios.ObterUsuario;

public sealed class ObterUsuarioHandler(IUsuarioPort usuarios)
{
    [NonTransactional]
    public async Task<UsuarioDto> Handle(ObterUsuarioRequest request, CancellationToken cancellationToken) =>
        await usuarios.ObterAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException("usuarios.usuario_nao_encontrado", "Usuário não encontrado.");
}
