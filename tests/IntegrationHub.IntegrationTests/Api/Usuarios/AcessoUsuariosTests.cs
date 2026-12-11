using Alba;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;

namespace IntegrationHub.IntegrationTests.Api.Usuarios;

// Lê as rotas de usuários e de auditoria que a Api mapeia de verdade: rota nova desses assuntos entra aqui sozinha.
public sealed class AcessoUsuariosTests(Infraestrutura infraestrutura)
{
    private const string IdExemplo = "0b9c2f4e-5d1a-4c7e-9a3b-2e8f6d1c4a77";

    private static readonly string[] Assuntos = ["api/v{version:apiVersion}/usuarios", "api/v{version:apiVersion}/auditoria"];

    [Fact]
    public async Task DeveResponder403SemChamarOKeycloak_QuandoUmAnalistaChamarCadaRota()
    {
        using var keycloak = new KeycloakFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, keycloak.Configurar);
        var tokenAnalista = TokenTeste.Gerar("1c2d3e4f-5a6b-4c7d-8e9f-0a1b2c3d4e5f", ["hub.analista"]);

        var resultados = new List<string>();
        foreach (var (metodo, url) in Rotas(host))
        {
            var resultado = await host.Scenario(cenario =>
            {
                cenario.Get.Url(url);
                cenario.ConfigureHttpContext(contexto => contexto.Request.Method = metodo);
                cenario.WithBearerToken(tokenAnalista);
                cenario.IgnoreStatusCode();
            });
            resultados.Add($"{metodo} {url}: {resultado.Context.Response.StatusCode}");
        }

        resultados.ShouldBe(
        [
            "GET /api/v1/usuarios: 403",
            $"GET /api/v1/usuarios/{IdExemplo}: 403",
            "POST /api/v1/usuarios: 403",
            $"PUT /api/v1/usuarios/{IdExemplo}: 403",
            $"PUT /api/v1/usuarios/{IdExemplo}/perfil: 403",
            $"POST /api/v1/usuarios/{IdExemplo}/desativacoes: 403",
            $"POST /api/v1/usuarios/{IdExemplo}/reativacoes: 403",
            $"POST /api/v1/usuarios/{IdExemplo}/senhas-temporarias: 403",
            $"DELETE /api/v1/usuarios/{IdExemplo}: 403",
            "GET /api/v1/auditoria: 403",
        ], ignoreOrder: true);
        keycloak.Chamadas().ShouldBeEmpty();
    }

    private static List<(string Metodo, string Url)> Rotas(IAlbaHost host) =>
        host.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(rota => Assuntos.Any(assunto => rota.RoutePattern.RawText?.TrimStart('/').StartsWith(assunto, StringComparison.Ordinal) == true))
            .SelectMany(rota => (rota.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? ["GET"])
                .Select(metodo => (metodo, Url(rota.RoutePattern))))
            .ToList();

    private static string Url(RoutePattern padrao) =>
        "/" + string.Join('/', padrao.PathSegments.Select(segmento => string.Concat(segmento.Parts.Select(parte => parte switch
        {
            RoutePatternLiteralPart literal => literal.Content,
            RoutePatternParameterPart { Name: "version" } => "1",
            RoutePatternParameterPart => IdExemplo,
            _ => string.Empty
        }))));
}
