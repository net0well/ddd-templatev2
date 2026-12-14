using System.Globalization;
using IntegrationHub.Application.Common.Pagination;
using IntegrationHub.Application.Ports;
using IntegrationHub.Application.TransferObjects.Usuarios;
using Wolverine.Attributes;

namespace IntegrationHub.Application.Queries.Usuarios.ListarUsuarios;

// O Keycloak não ordena por nome: a ordem e a página saem daqui, sobre todos os que casam com a busca.
public sealed class ListarUsuariosHandler(IUsuarioPort usuarios)
{
    private static readonly StringComparer ComparadorPtBr = StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

    [NonTransactional]
    public async Task<PagedResponse<UsuarioResumoDto>> Handle(ListarUsuariosRequest request, CancellationToken cancellationToken)
    {
        var encontrados = await usuarios.ListarAsync(request.Busca, cancellationToken);
        // Conta em long para uma página muito alta não estourar o int.
        var pular = (int)Math.Min((long)(request.Pagina - 1) * request.TamanhoPagina, int.MaxValue);

        var itens = encontrados
            .OrderBy(usuario => $"{usuario.Nome} {usuario.Sobrenome}", ComparadorPtBr)
            .ThenBy(usuario => usuario.Email, ComparadorPtBr)
            .ThenBy(usuario => usuario.Id, StringComparer.Ordinal)
            .Skip(pular)
            .Take(request.TamanhoPagina + 1)
            .ToList();

        return PagedResponse<UsuarioResumoDto>.Criar(itens, request.Pagina, request.TamanhoPagina);
    }
}
