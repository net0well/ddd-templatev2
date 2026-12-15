using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.Application.Commands.Oportunidades.AtualizarOportunidade;

public sealed class AtualizarOportunidadeValidator : AbstractValidator<AtualizarOportunidadeRequest>
{
    public AtualizarOportunidadeValidator()
    {
        RuleFor(request => request.IdCrm).IdCrm();
        RuleFor(request => request)
            .Must(request => request.Etapa is not null || request.Valor is not null || request.DataFechamento is not null)
            .WithMessage("Informe pelo menos um campo para atualizar.");
        RuleFor(request => request.Etapa).TextoAlteravel(255);
        // Sem limite de dígitos inteiros: um valor acima do que o campo de moeda guarda volta como recusa do Salesforce.
        RuleFor(request => request.Valor)
            .Cascade(CascadeMode.Stop)
            .GreaterThanOrEqualTo(0m)
            .Must(valor => valor is null || decimal.Round(valor.Value, 2) == valor.Value)
            .WithMessage("'{PropertyName}' aceita no máximo 2 casas decimais.");
    }
}
