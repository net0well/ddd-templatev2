namespace IntegrationHub.Application.Common.Exceptions;

public sealed class ConflictException(string codigo, string mensagem) : Exception(mensagem)
{
    public string Codigo { get; } = codigo;
}
