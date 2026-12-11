using System.Buffers;
using FluentValidation;

namespace IntegrationHub.Application.Common.Validation;

public static class RuleBuilderExtensions
{
    private const int MaximoDeRegistrosPuladosNoCrm = 2000;
    private const string ValorQueApagaNoBulk = "#N/A";

    // O que o perfil de usuário do Keycloak 26.8 recusa em nome e sobrenome: estes sinais, os caracteres de controle do
    // ASCII e as quebras de linha do Unicode. Recusados aqui, não chegam ao 400 genérico do Keycloak.
    private const string SinaisProibidosEmNome = "!\"#$%&()*/;<=>?[\\]^{|}~§";
    private static readonly SearchValues<char> ProibidosEmNome = SearchValues.Create(
        SinaisProibidosEmNome + "\u007F\u0085\u2028\u2029" + new string([.. Enumerable.Range(0, 0x20).Select(codigo => (char)codigo)]));

    public static IRuleBuilderOptions<T, string> IdCrm<T>(this IRuleBuilder<T, string> regra) =>
        regra.Must(valor => valor is { Length: 18 } && valor.All(char.IsAsciiLetterOrDigit))
            .WithMessage("Informe um ID do Salesforce com 18 caracteres.");

    // Nulo é campo não informado; o texto informado não pode ser vazio nem #N/A, que apaga o campo no Bulk.
    public static IRuleBuilderOptions<T, string?> TextoAlteravel<T>(this IRuleBuilder<T, string?> regra, int tamanho) =>
        regra
            .Must(valor => valor is null || !string.IsNullOrWhiteSpace(valor))
            .WithMessage("'{PropertyName}' não pode ficar vazio.")
            .Must(valor => !string.Equals(valor?.Trim(), ValorQueApagaNoBulk, StringComparison.OrdinalIgnoreCase))
            .WithMessage($"'{{PropertyName}}' não aceita o valor {ValorQueApagaNoBulk}.")
            .MaximumLength(tamanho);

    // O id do usuário no Keycloak é um GUID com hífens; qualquer outra forma não chega ao caminho da Admin API. O tamanho
    // fixo recusa os espaços nas pontas, que o TryParseExact aceitaria.
    public static IRuleBuilderOptions<T, string> IdUsuario<T>(this IRuleBuilder<T, string> regra) =>
        regra.Must(valor => valor is { Length: 36 } && Guid.TryParseExact(valor, "D", out _))
            .WithMessage("Informe um id de usuário válido.");

    // Para na primeira regra quebrada: o campo mostra uma mensagem só.
    public static IRuleBuilderOptions<T, string> NomeUsuario<T>(this IRuleBuilderInitial<T, string> regra) =>
        regra.Cascade(CascadeMode.Stop)
            .NotEmpty()
            .MaximumLength(100)
            .Must(valor => !valor.AsSpan().ContainsAny(ProibidosEmNome))
            .WithMessage($"'{{PropertyName}}' não aceita os caracteres {string.Join(' ', SinaisProibidosEmNome.ToCharArray())}.");

    public static IRuleBuilderOptions<T, string> EmailUsuario<T>(this IRuleBuilderInitial<T, string> regra) =>
        regra.Cascade(CascadeMode.Stop)
            .NotEmpty()
            .EmailAddress()
            .MaximumLength(254);

    // Conta em long para uma página muito alta não estourar o int e passar pelo limite.
    public static IRuleBuilderOptions<T, int> PaginaDentroDoLimiteDoCrm<T>(
        this IRuleBuilder<T, int> regra, Func<T, int> tamanhoPagina) =>
        regra.Must((request, pagina) => ((long)pagina - 1) * tamanhoPagina(request) <= MaximoDeRegistrosPuladosNoCrm)
            .WithMessage("Use filtros para ir além dos 2.000 primeiros registros.");
}
