using Asp.Versioning.ApiExplorer;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace IntegrationHub.Api.Swagger;

// Um documento por versão declarada nos controllers (/swagger/v1/swagger.json, /swagger/v2/swagger.json...).
public sealed class ConfigurarSwaggerPorVersao(IApiVersionDescriptionProvider versoes) : IConfigureOptions<SwaggerGenOptions>
{
    public void Configure(SwaggerGenOptions options)
    {
        foreach (var versao in versoes.ApiVersionDescriptions)
        {
            options.SwaggerDoc(versao.GroupName, new OpenApiInfo
            {
                Title = "IntegrationHub API",
                Version = versao.ApiVersion.ToString()
            });
        }
    }
}
