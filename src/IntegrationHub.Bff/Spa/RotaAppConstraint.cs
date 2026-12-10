using System.Globalization;

namespace IntegrationHub.Bff.Spa;

// Rota do app é todo caminho que não termina numa extensão dos arquivos do build: um trecho com ponto
// (/usuarios/joao.silva) recebe o app, e um arquivo do build que não existe dá 404.
public sealed class RotaAppConstraint : IRouteConstraint
{
    public const string Nome = "rotaapp";

    private static readonly HashSet<string> ExtensoesDoBuild = new(StringComparer.OrdinalIgnoreCase)
    {
        ".js", ".mjs", ".css", ".map", ".woff", ".woff2", ".ttf", ".svg", ".png", ".jpg", ".jpeg", ".gif", ".ico", ".txt",
        ".json", ".webmanifest",
    };

    public bool Match(HttpContext? httpContext, IRouter? route, string routeKey, RouteValueDictionary values, RouteDirection routeDirection) =>
        !ExtensoesDoBuild.Contains(Path.GetExtension(Convert.ToString(values.GetValueOrDefault(routeKey), CultureInfo.InvariantCulture) ?? string.Empty));
}
