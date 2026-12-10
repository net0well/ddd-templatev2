using System.Text;
using Microsoft.Extensions.Logging;

namespace IntegrationHub.Web.Tests.Swagger;

// Escreve no LogsDeTeste o registro já com a categoria, a mensagem, os valores do estado, os escopos e a exceção.
public sealed class RegistradorDeTeste(LogsDeTeste logs, string categoria) : ILogger
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => logs.Escopos?.Push(state);

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var texto = new StringBuilder().Append(categoria).Append(' ').Append(formatter(state, exception));
        Acrescentar(texto, state);
        logs.Escopos?.ForEachScope((escopo, destino) => Acrescentar(destino, escopo), texto);
        texto.Append(' ').Append(exception);
        logs.Guardar(logLevel, texto.ToString());
    }

    private static void Acrescentar(StringBuilder texto, object? valor)
    {
        if (valor is IEnumerable<KeyValuePair<string, object?>> campos)
        {
            foreach (var campo in campos)
                texto.Append(' ').Append(campo.Key).Append('=').Append(campo.Value);
        }
        else
        {
            texto.Append(' ').Append(valor);
        }
    }
}
