using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.Application.Queries.Produtos.ListarPrecosProduto;

public sealed class ListarPrecosProdutoValidator : AbstractValidator<ListarPrecosProdutoRequest>
{
    public ListarPrecosProdutoValidator() => RuleFor(request => request.IdCrm).IdCrm();
}
