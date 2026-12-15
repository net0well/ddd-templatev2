using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.Application.Queries.Produtos.ObterProduto;

public sealed class ObterProdutoValidator : AbstractValidator<ObterProdutoRequest>
{
    public ObterProdutoValidator() => RuleFor(request => request.IdCrm).IdCrm();
}
