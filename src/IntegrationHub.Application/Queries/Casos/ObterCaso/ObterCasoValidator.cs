using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.Application.Queries.Casos.ObterCaso;

public sealed class ObterCasoValidator : AbstractValidator<ObterCasoRequest>
{
    public ObterCasoValidator() => RuleFor(request => request.IdCrm).IdCrm();
}
