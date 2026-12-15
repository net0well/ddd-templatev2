using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.Application.Commands.Contas.AtualizarConta;

public sealed class AtualizarContaValidator : AbstractValidator<AtualizarContaRequest>
{
    public AtualizarContaValidator()
    {
        RuleFor(request => request.IdCrm).IdCrm();
        RuleFor(request => request)
            .Must(request => request.Nome is not null || request.Telefone is not null || request.Site is not null || request.Setor is not null)
            .WithMessage("Informe pelo menos um campo para atualizar.");
        RuleFor(request => request.Nome).TextoAlteravel(255);
        RuleFor(request => request.Telefone).TextoAlteravel(40);
        RuleFor(request => request.Site).TextoAlteravel(255);
        RuleFor(request => request.Setor).TextoAlteravel(255);
    }
}
