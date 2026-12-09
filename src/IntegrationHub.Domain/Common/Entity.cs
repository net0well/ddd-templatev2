namespace IntegrationHub.Domain.Common;

public abstract class Entity
{
    public Guid Id { get; init; }

    protected void CheckRule(IBusinessRule regra)
    {
        if (regra.IsBroken())
            throw new BusinessRuleViolationException(regra);
    }
}
