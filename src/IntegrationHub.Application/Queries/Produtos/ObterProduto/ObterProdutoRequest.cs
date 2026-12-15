using IntegrationHub.Application.Common.Logging;
using IntegrationHub.Application.TransferObjects.Auditoria;

namespace IntegrationHub.Application.Queries.Produtos.ObterProduto;

public sealed record ObterProdutoRequest(string IdCrm, AutorDto Autor)
{
    // O idCrm vem da rota e chega ao log antes da validação: uma quebra nele não abre linha nova.
    public override string ToString() => $"{nameof(ObterProdutoRequest)} {{ IdCrm = {LogHelper.UmaLinha(IdCrm)}, Autor = {Autor} }}";
}
