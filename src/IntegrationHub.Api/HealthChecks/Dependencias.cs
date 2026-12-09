namespace IntegrationHub.Api.HealthChecks;

// Health checks das dependências, usados pelo /health e pelo status.
public static class Dependencias
{
    public const string Tag = "dependencia";
    public const string PostgreSql = "PostgreSQL";
    public const string RabbitMq = "RabbitMQ";
    public const string Keycloak = "Keycloak";
}
