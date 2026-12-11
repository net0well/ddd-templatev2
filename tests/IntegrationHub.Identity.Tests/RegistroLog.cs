using Microsoft.Extensions.Logging;

namespace IntegrationHub.Identity.Tests;

public sealed record RegistroLog(string Categoria, LogLevel Nivel, string Texto);
