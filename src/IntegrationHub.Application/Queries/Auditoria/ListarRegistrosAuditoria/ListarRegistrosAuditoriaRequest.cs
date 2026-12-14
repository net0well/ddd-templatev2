using IntegrationHub.Domain.Auditoria;

namespace IntegrationHub.Application.Queries.Auditoria.ListarRegistrosAuditoria;

// Período com De inclusive e Ate exclusive; Autor é o começo do nome de quem fez.
public sealed record ListarRegistrosAuditoriaRequest(
    DateTimeOffset? De,
    DateTimeOffset? Ate,
    AcaoAuditoria? Acao,
    string? Autor,
    int Pagina = 1,
    int TamanhoPagina = 50)
{
    // O filtro de quem fez é parte de um nome: fica fora do log que o Wolverine escreve quando a consulta falha.
    public override string ToString() =>
        $"{nameof(ListarRegistrosAuditoriaRequest)} {{ De = {De}, Ate = {Ate}, Acao = {Acao}, Pagina = {Pagina}, TamanhoPagina = {TamanhoPagina} }}";
}
