using IntegrationHub.SharedKernel.Exceptions;
using IntegrationHub.SharedKernel.Rules;

namespace IntegrationHub.SharedKernel.Primitives;

public abstract class Entity
{
    public Guid Id { get; init; }

    protected void CheckRule(IBusinessRule regra)
    {
        if (regra.IsBroken())
            throw new BusinessRuleViolationException(regra);
    }
}
