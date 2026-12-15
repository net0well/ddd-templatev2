using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.Application.Queries.Produtos.ListarProdutos;

public sealed class ListarProdutosValidator : AbstractValidator<ListarProdutosRequest>
{
    public ListarProdutosValidator()
    {
        RuleFor(request => request.Nome).MaximumLength(80);
        RuleFor(request => request.Pagina)
            .Cascade(CascadeMode.Stop)
            .GreaterThanOrEqualTo(1)
            .PaginaDentroDoLimiteDoCrm(request => request.TamanhoPagina);
        RuleFor(request => request.TamanhoPagina).InclusiveBetween(1, 100);
    }
}
