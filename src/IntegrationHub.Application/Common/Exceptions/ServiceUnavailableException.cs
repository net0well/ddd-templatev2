namespace IntegrationHub.Application.Common.Exceptions;

// Sistema externo fora do ar, com erro de servidor ou lento demais; o código diz qual sistema.
public sealed class ServiceUnavailableException(string codigo, string mensagem) : Exception(mensagem)
{
    public string Codigo { get; } = codigo;
}
