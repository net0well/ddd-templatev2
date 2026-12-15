using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.Application.Queries.Leads.ObterLead;

public sealed class ObterLeadValidator : AbstractValidator<ObterLeadRequest>
{
    public ObterLeadValidator() => RuleFor(request => request.IdCrm).IdCrm();
}
