using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.IntegrationTests.Api.Exemplos;

public sealed class ValidarRegistrosValidator : AbstractValidator<ValidarRegistrosRequest>
{
    public ValidarRegistrosValidator() =>
        RuleForEach(request => request.Registros).ChildRules(registro => registro.RuleFor(r => r.IdUsuario).IdUsuario());
}
