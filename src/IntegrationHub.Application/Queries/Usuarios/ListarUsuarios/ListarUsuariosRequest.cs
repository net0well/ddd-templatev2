namespace IntegrationHub.Application.Queries.Usuarios.ListarUsuarios;

public sealed record ListarUsuariosRequest(string? Busca, int Pagina = 1, int TamanhoPagina = 20)
{
    // O termo da busca pode ser nome ou e-mail: fica fora do log que o Wolverine escreve quando a consulta falha.
    public override string ToString() => $"{nameof(ListarUsuariosRequest)} {{ Pagina = {Pagina}, TamanhoPagina = {TamanhoPagina} }}";
}
