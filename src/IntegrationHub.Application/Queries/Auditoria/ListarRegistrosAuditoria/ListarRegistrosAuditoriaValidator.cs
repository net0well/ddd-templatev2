using FluentValidation;

namespace IntegrationHub.Application.Queries.Auditoria.ListarRegistrosAuditoria;

public sealed class ListarRegistrosAuditoriaValidator : AbstractValidator<ListarRegistrosAuditoriaRequest>
{
    public ListarRegistrosAuditoriaValidator()
    {
        RuleFor(request => request.De)
            .Must((request, de) => de is null || request.Ate is null || de < request.Ate)
            .WithMessage("A data inicial deve ser anterior à final.");
        RuleFor(request => request.Autor).MaximumLength(100);
        RuleFor(request => request.Pagina).GreaterThanOrEqualTo(1);
        RuleFor(request => request.TamanhoPagina).InclusiveBetween(1, 100);
    }
}
