using FluentValidation;

namespace IntegrationHub.Application.Queries.Usuarios.ListarUsuarios;

public sealed class ListarUsuariosValidator : AbstractValidator<ListarUsuariosRequest>
{
    public ListarUsuariosValidator()
    {
        RuleFor(request => request.Busca).MaximumLength(100);
        RuleFor(request => request.Pagina).GreaterThanOrEqualTo(1);
        RuleFor(request => request.TamanhoPagina).InclusiveBetween(1, 100);
    }
}
