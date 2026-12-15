using IntegrationHub.Application.Common.Logging;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Commands.Oportunidades.AtualizarOportunidade;

// Campo nulo não muda no CRM.
public sealed record AtualizarOportunidadeRequest(string IdCrm, string? Etapa, decimal? Valor, DateOnly? DataFechamento, AutorDto Autor)
{
    // Os valores enviados ficam fora do log que o Wolverine escreve quando a atualização falha.
    // O idCrm da rota sai numa linha só.
    public override string ToString() => $"{nameof(AtualizarOportunidadeRequest)} {{ IdCrm = {LogHelper.UmaLinha(IdCrm)}, Autor = {Autor} }}";
}
