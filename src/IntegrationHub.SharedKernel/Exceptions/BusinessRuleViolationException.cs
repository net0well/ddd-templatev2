using IntegrationHub.SharedKernel.Rules;

namespace IntegrationHub.SharedKernel.Exceptions;

public sealed class BusinessRuleViolationException(IBusinessRule regra) : DomainException(regra.Message)
{
    public string Code { get; } = regra.Code;
}
