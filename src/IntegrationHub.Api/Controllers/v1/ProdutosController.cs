using Asp.Versioning;
using IntegrationHub.Api.Authorization;
using IntegrationHub.Application.Common.Pagination;
using IntegrationHub.Application.Queries.Produtos.ListarPrecosProduto;
using IntegrationHub.Application.Queries.Produtos.ListarProdutos;
using IntegrationHub.Application.Queries.Produtos.ObterProduto;
using IntegrationHub.Application.TransferObjects.Produtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;

namespace IntegrationHub.Api.Controllers.v1;

// Cada chamada gasta a cota do Salesforce. Produtos e preços não têm dados pessoais. O idCrm inválido chega ao validator,
// que responde 400 sem chamar o Salesforce.
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/produtos")]
[Authorize(Policy = Politicas.HubAnalista)]
[EnableRateLimiting(RateLimitPolicies.Salesforce)]
public sealed class ProdutosController(IMessageBus bus) : ApiControllerBase
{
    [HttpGet]
    [EndpointSummary("Lista os produtos direto do Salesforce, em ordem de nome, com busca pelo começo do nome e filtro pela situação")]
    [ProducesResponseType<PagedResponse<ProdutoDto>>(StatusCodes.Status200OK)]
    public Task<PagedResponse<ProdutoDto>> Listar(
        string? nome, bool? ativo, int pagina = 1, int tamanhoPagina = 20, CancellationToken cancellationToken = default) =>
        bus.InvokeAsync<PagedResponse<ProdutoDto>>(
            new ListarProdutosRequest(Filtro(nome), ativo, Autor, pagina, tamanhoPagina), cancellationToken);

    [HttpGet("{idCrm}")]
    [EndpointSummary("Mostra um produto direto do Salesforce, ativo ou inativo")]
    [ProducesResponseType<ProdutoDto>(StatusCodes.Status200OK)]
    public Task<ProdutoDto> Obter(string idCrm, CancellationToken cancellationToken) =>
        bus.InvokeAsync<ProdutoDto>(new ObterProdutoRequest(idCrm, Autor), cancellationToken);

    // A resposta é a lista, sem paginação.
    [HttpGet("{idCrm}/precos")]
    [EndpointSummary("Lista os preços ativos do produto direto do Salesforce, nos catálogos ativos, em ordem de catálogo")]
    [ProducesResponseType<IReadOnlyList<PrecoProdutoDto>>(StatusCodes.Status200OK)]
    public async Task<IReadOnlyList<PrecoProdutoDto>> ListarPrecos(string idCrm, CancellationToken cancellationToken) =>
        (await bus.InvokeAsync<PrecosProdutoDto>(new ListarPrecosProdutoRequest(idCrm, Autor), cancellationToken)).Itens;
}
