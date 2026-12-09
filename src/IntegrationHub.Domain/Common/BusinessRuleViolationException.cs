namespace IntegrationHub.Domain.Common;

public sealed class BusinessRuleViolationException(IBusinessRule regra) : DomainException(regra.Message)
{
    public string Code { get; } = regra.Code;
}
