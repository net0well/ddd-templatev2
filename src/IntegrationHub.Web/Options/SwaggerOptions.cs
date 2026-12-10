namespace IntegrationHub.Web.Options;

// O padrão ["v1"] fica no appsettings.json: valor inicial numa lista seria somado ao que vem da configuração.
public sealed class SwaggerOptions
{
    public const string Secao = "Swagger";

    public IReadOnlyList<string> Versoes { get; set; } = [];
}
