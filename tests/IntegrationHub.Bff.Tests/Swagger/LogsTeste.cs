using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace IntegrationHub.Bff.Tests.Swagger;

// Provedor de log que guarda cada registro que passa pelos filtros do BFF, com o texto inteiro que um exportador
// veria: categoria, mensagem, valores, escopos e exceção.
public sealed class LogsTeste : ILoggerProvider, ISupportExternalScope
{
    private readonly ConcurrentQueue<(LogLevel Nivel, string Texto)> _registros = new();

    public IExternalScopeProvider? Escopos { get; private set; }

    public List<(LogLevel Nivel, string Texto)> Registros => _registros.ToList();

    public ILogger CreateLogger(string categoryName) => new RegistradorTeste(this, categoryName);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => Escopos = scopeProvider;

    public void Guardar(LogLevel nivel, string texto) => _registros.Enqueue((nivel, texto));

    public void Dispose()
    {
    }
}
