using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.Application.Queries.Leads.ListarLeads;

public sealed class ListarLeadsValidator : AbstractValidator<ListarLeadsRequest>
{
    public ListarLeadsValidator()
    {
        RuleFor(request => request.Nome).MaximumLength(80);
        RuleFor(request => request.Status).MaximumLength(80);
        RuleFor(request => request.Pagina)
            .Cascade(CascadeMode.Stop)
            .GreaterThanOrEqualTo(1)
            .PaginaDentroDoLimiteDoCrm(request => request.TamanhoPagina);
        RuleFor(request => request.TamanhoPagina).InclusiveBetween(1, 100);
    }
}
