using IntegrationHub.Application.Common.Logging;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Commands.Contatos.AtualizarContato;

// Campo nulo não muda no CRM.
public sealed record AtualizarContatoRequest(string IdCrm, string? Email, string? Telefone, string? Cargo, AutorDto Autor)
{
    // E-mail, telefone e cargo são dados pessoais: ficam fora do log que o Wolverine escreve quando a atualização falha.
    // O idCrm da rota sai numa linha só.
    public override string ToString() => $"{nameof(AtualizarContatoRequest)} {{ IdCrm = {LogHelper.UmaLinha(IdCrm)}, Autor = {Autor} }}";
}
