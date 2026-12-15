namespace IntegrationHub.Application.Common.Logging;

public static class LogHelper
{
    // O texto vindo da rota ou da query entra no log numa linha só: o retorno de carro e a quebra de linha viram o texto
    // \r e \n, e um valor com quebra não forja uma linha nova.
    public static string? UmaLinha(string? texto) =>
        texto?.Replace("\r", "\\r", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal);
}
