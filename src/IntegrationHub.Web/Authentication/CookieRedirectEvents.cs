using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace IntegrationHub.Web.Authentication;

// As chamadas repassadas para a Api (feitas pela tela do Swagger) recebem 401 e 403 como status; redirecionar para
// o login ou para a página de acesso negado só serve ao navegador abrindo uma página.
public static class CookieRedirectEvents
{
    public static Task SemSessao(RedirectContext<CookieAuthenticationOptions> contexto) =>
        Responder(contexto, StatusCodes.Status401Unauthorized);

    public static Task SemPermissao(RedirectContext<CookieAuthenticationOptions> contexto) =>
        Responder(contexto, StatusCodes.Status403Forbidden);

    private static Task Responder(RedirectContext<CookieAuthenticationOptions> contexto, int status)
    {
        if (EhChamadaDaApi(contexto.Request.Path))
            contexto.Response.StatusCode = status;
        else
            contexto.Response.Redirect(contexto.RedirectUri);

        return Task.CompletedTask;
    }

    // /api/... e /swagger/{versao}/swagger.json
    private static bool EhChamadaDaApi(PathString caminho) =>
        caminho.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
        || (caminho.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase, out var resto)
            && resto.Value?.Split('/') is ["", { Length: > 0 }, var arquivo]
            && arquivo.Equals("swagger.json", StringComparison.OrdinalIgnoreCase));
}
