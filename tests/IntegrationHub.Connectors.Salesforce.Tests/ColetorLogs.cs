using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace IntegrationHub.Connectors.Salesforce.Tests;

// Guarda cada log, de Trace para cima, com a categoria, o nível e o texto: mensagem, propriedades e exceção. O nível
// mínimo continua sendo o do host; o teste que olha os níveis baixos liga o Trace nele.
public sealed class ColetorLogs : ILoggerProvider
{
    private readonly ConcurrentQueue<RegistroLog> _registros = new();

    public IReadOnlyCollection<RegistroLog> Registros => _registros;

    public IReadOnlyList<RegistroLog> Da<TCategoria>() =>
        _registros.Where(registro => registro.Categoria == typeof(TCategoria).FullName).ToList();

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, this);

    public void Dispose()
    {
    }

    private sealed class Logger(string categoria, ColetorLogs coletor) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;

            var partes = new List<string> { formatter(state, exception) };
            if (state is IEnumerable<KeyValuePair<string, object?>> propriedades)
                partes.AddRange(propriedades.Select(propriedade => $"{propriedade.Key}={propriedade.Value}"));
            if (exception is not null)
                partes.Add(exception.ToString());

            coletor._registros.Enqueue(new RegistroLog(categoria, logLevel, string.Join(" | ", partes)));
        }
    }
}
