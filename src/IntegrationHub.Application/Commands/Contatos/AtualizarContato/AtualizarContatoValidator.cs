using FluentValidation;
using IntegrationHub.Application.Common.Validation;

namespace IntegrationHub.Application.Commands.Contatos.AtualizarContato;

public sealed class AtualizarContatoValidator : AbstractValidator<AtualizarContatoRequest>
{
    public AtualizarContatoValidator()
    {
        RuleFor(request => request.IdCrm).IdCrm();
        RuleFor(request => request)
            .Must(request => request.Email is not null || request.Telefone is not null || request.Cargo is not null)
            .WithMessage("Informe pelo menos um campo para atualizar.");
        RuleFor(request => request.Email).EmailAlteravel();
        RuleFor(request => request.Telefone).TextoAlteravel(40);
        RuleFor(request => request.Cargo).TextoAlteravel(128);
    }
}
