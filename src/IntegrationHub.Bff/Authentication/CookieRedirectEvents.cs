using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace IntegrationHub.Bff.Authentication;

// As chamadas repassadas para a Api e as chamadas do app ao BFF recebem 401 e 403 como status; redirecionar para o
// login ou para a página de acesso negado só serve ao navegador abrindo uma página.
public static class CookieRedirectEvents
{
    public static Task SemSessao(RedirectContext<CookieAuthenticationOptions> contexto) =>
        Responder(contexto, StatusCodes.Status401Unauthorized);

    public static Task SemPermissao(RedirectContext<CookieAuthenticationOptions> contexto) =>
        Responder(contexto, StatusCodes.Status403Forbidden);

    private static Task Responder(RedirectContext<CookieAuthenticationOptions> contexto, int status)
    {
        if (EhChamadaDaApi(contexto.HttpContext))
            contexto.Response.StatusCode = status;
        else
            contexto.Response.Redirect(contexto.RedirectUri);

        return Task.CompletedTask;
    }

    // Decide pela policy do endpoint que a rota achou, não pelo caminho escrito (barra no fim, maiúsculas).
    private static bool EhChamadaDaApi(HttpContext contexto) =>
        contexto.GetEndpoint()?.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .Any(autorizacao => autorizacao.Policy is Politicas.HubAdminApi or Politicas.HubAnalistaApi or Politicas.SessaoApi) == true;
}
