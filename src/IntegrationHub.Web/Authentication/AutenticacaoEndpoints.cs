using IntegrationHub.Web.Swagger;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace IntegrationHub.Web.Authentication;

public static class AutenticacaoEndpoints
{
    private const string PaginaInicial = "/rest";

    public static IEndpointRouteBuilder MapAutenticacao(this IEndpointRouteBuilder rotas)
    {
        rotas.MapGet("/", () => TypedResults.Redirect(PaginaInicial)).AllowAnonymous();

        rotas.MapGet("/authentication/login", (string? returnUrl) => TypedResults.Challenge(
                new AuthenticationProperties { RedirectUri = DestinoLocal(returnUrl) },
                [OpenIdConnectDefaults.AuthenticationScheme]))
            .AllowAnonymous();

        // Sai do cookie e do Keycloak, que recebe o id_token_hint e devolve o navegador para a /rest; sem sessão, a
        // /rest leva de novo ao login. Só o app manda o X-CSRF: um formulário de outro site não consegue mandá-lo.
        rotas.MapPost("/authentication/logout", (HttpContext contexto) =>
                contexto.Request.Headers[ApiForwardingTransform.CabecalhoCsrf] == "1"
                    ? Results.SignOut(
                        new AuthenticationProperties { RedirectUri = PaginaInicial },
                        [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme])
                    : Results.StatusCode(StatusCodes.Status403Forbidden))
            .RequireAuthorization();

        return rotas;
    }

    // Só caminho do próprio Web: "//site", "/\site" e caracteres de controle levariam o navegador para fora.
    private static string DestinoLocal(string? returnUrl) =>
        returnUrl is ['/', ..] && (returnUrl.Length == 1 || returnUrl[1] is not ('/' or '\\')) && !returnUrl.Any(char.IsControl)
            ? returnUrl
            : PaginaInicial;
}
