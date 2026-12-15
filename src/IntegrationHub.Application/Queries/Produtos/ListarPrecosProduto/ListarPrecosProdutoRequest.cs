using IntegrationHub.Application.Common.Logging;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Queries.Produtos.ListarPrecosProduto;

public sealed record ListarPrecosProdutoRequest(string IdCrm, AutorDto Autor)
{
    // O idCrm vem da rota e chega ao log antes da validação: uma quebra nele não abre linha nova.
    public override string ToString() => $"{nameof(ListarPrecosProdutoRequest)} {{ IdCrm = {LogHelper.UmaLinha(IdCrm)}, Autor = {Autor} }}";
}
