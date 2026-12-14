using Microsoft.Extensions.Logging;

namespace IntegrationHub.Connectors.Salesforce.Tests;

public sealed record RegistroLog(string Categoria, LogLevel Nivel, string Texto);
