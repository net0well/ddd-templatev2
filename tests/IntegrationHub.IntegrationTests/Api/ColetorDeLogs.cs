using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace IntegrationHub.IntegrationTests.Api;

// Guarda o texto de cada log Information ou acima: mensagem, propriedades, escopos e exceção.
public sealed class ColetorDeLogs : ILoggerProvider, ISupportExternalScope
{
    private readonly ConcurrentQueue<string> _registros = new();
    private IExternalScopeProvider? _escopos;

    public IReadOnlyCollection<string> Registros => _registros;

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, this);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _escopos = scopeProvider;

    public void Dispose()
    {
    }

    private sealed class Logger(string categoria, ColetorDeLogs coletor) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull =>
            coletor._escopos?.Push(state);

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;

            var partes = new List<string> { categoria, formatter(state, exception) };
            if (state is IEnumerable<KeyValuePair<string, object?>> propriedades)
                partes.AddRange(propriedades.Select(propriedade => $"{propriedade.Key}={propriedade.Value}"));
            coletor._escopos?.ForEachScope((escopo, lista) => lista.Add(Texto(escopo)), partes);
            if (exception is not null)
                partes.Add(exception.ToString());

            coletor._registros.Enqueue(string.Join(" | ", partes));
        }

        private static string Texto(object? escopo) => escopo is IEnumerable<KeyValuePair<string, object?>> valores
            ? string.Join(", ", valores.Select(valor => $"{valor.Key}={valor.Value}"))
            : escopo?.ToString() ?? string.Empty;
    }
}
