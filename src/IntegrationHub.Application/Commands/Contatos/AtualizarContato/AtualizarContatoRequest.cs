using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Commands.Contatos.AtualizarContato;

// Campo nulo não muda no CRM.
public sealed record AtualizarContatoRequest(string IdCrm, string? Email, string? Telefone, string? Cargo, AutorDto Autor)
{
    // E-mail, telefone e cargo são dados pessoais: ficam fora do log que o Wolverine escreve quando a atualização falha.
    public override string ToString() => $"{nameof(AtualizarContatoRequest)} {{ IdCrm = {IdCrm}, Autor = {Autor} }}";
}
