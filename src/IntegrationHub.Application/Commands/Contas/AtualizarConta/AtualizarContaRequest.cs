using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Commands.Contas.AtualizarConta;

// Campo nulo não muda no CRM.
public sealed record AtualizarContaRequest(string IdCrm, string? Nome, string? Telefone, string? Site, string? Setor, AutorDto Autor)
{
    // Os valores enviados ficam fora do log que o Wolverine escreve quando a atualização falha.
    public override string ToString() => $"{nameof(AtualizarContaRequest)} {{ IdCrm = {IdCrm}, Autor = {Autor} }}";
}
