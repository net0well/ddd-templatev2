using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.Application.Queries.Casos.ListarCasos;

public sealed class ListarCasosValidator : AbstractValidator<ListarCasosRequest>
{
    public ListarCasosValidator()
    {
        // Vazio ou só com espaços é filtro não informado.
        RuleFor(request => request.ContaIdCrm!).IdCrm().When(request => !string.IsNullOrWhiteSpace(request.ContaIdCrm));
        RuleFor(request => request.Status).MaximumLength(80);
        RuleFor(request => request.Pagina)
            .Cascade(CascadeMode.Stop)
            .GreaterThanOrEqualTo(1)
            .PaginaDentroDoLimiteDoCrm(request => request.TamanhoPagina);
        RuleFor(request => request.TamanhoPagina).InclusiveBetween(1, 100);
    }
}
