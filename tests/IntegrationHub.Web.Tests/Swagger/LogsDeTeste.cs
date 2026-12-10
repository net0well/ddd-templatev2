using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace IntegrationHub.Web.Tests.Swagger;

// Provedor de log que guarda cada registro que passa pelos filtros do Web, com o texto inteiro que um exportador
// veria: categoria, mensagem, valores, escopos e exceção.
public sealed class LogsDeTeste : ILoggerProvider, ISupportExternalScope
{
    private readonly ConcurrentQueue<(LogLevel Nivel, string Texto)> _registros = new();

    public IExternalScopeProvider? Escopos { get; private set; }

    public List<(LogLevel Nivel, string Texto)> Registros => _registros.ToList();

    public ILogger CreateLogger(string categoryName) => new RegistradorDeTeste(this, categoryName);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => Escopos = scopeProvider;

    public void Guardar(LogLevel nivel, string texto) => _registros.Enqueue((nivel, texto));

    public void Dispose()
    {
    }
}
