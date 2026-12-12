using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace IntegrationHub.Bff.Authentication;

// As chamadas repassadas para a Api e as chamadas do app ao BFF recebem 401 e 403 como status; redirecionar para o
// login ou para a página de acesso negado só serve ao navegador abrindo uma página.
public static class CookieRedirectEvents
{
    public static Task SemSessao(RedirectContext<CookieAuthenticationOptions> contexto)
    {
        if (EhChamadaDaApi(contexto.HttpContext))
            contexto.Response.StatusCode = StatusCodes.Status401Unauthorized;
        else
            contexto.Response.Redirect(contexto.RedirectUri);

        return Task.CompletedTask;
    }

    // A página de acesso negado recebe o papel que a página pedida exige, para dizer ao usuário qual falta.
    public static Task SemPermissao(RedirectContext<CookieAuthenticationOptions> contexto)
    {
        if (EhChamadaDaApi(contexto.HttpContext))
            contexto.Response.StatusCode = StatusCodes.Status403Forbidden;
        else
            contexto.Response.Redirect(ComOPapelExigido(contexto.HttpContext, contexto.RedirectUri));

        return Task.CompletedTask;
    }

    // Decide pela policy do endpoint que a rota achou, não pelo caminho escrito (barra no fim, maiúsculas).
    private static bool EhChamadaDaApi(HttpContext contexto) =>
        contexto.GetEndpoint()?.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .Any(autorizacao => autorizacao.Policy is Politicas.HubAdminApi or Politicas.HubAnalistaApi or Politicas.SessaoApi) == true;

    // O papel vem da própria policy da página, não de uma lista à parte.
    private static string ComOPapelExigido(HttpContext contexto, string destino)
    {
        var opcoes = contexto.RequestServices.GetRequiredService<IOptions<AuthorizationOptions>>().Value;
        var papel = (contexto.GetEndpoint()?.Metadata.GetOrderedMetadata<IAuthorizeData>() ?? [])
            .Select(autorizacao => autorizacao.Policy is { } nome ? opcoes.GetPolicy(nome) : null)
            .SelectMany(politica => politica?.Requirements.OfType<RolesAuthorizationRequirement>() ?? [])
            .SelectMany(requisito => requisito.AllowedRoles)
            .FirstOrDefault();

        return papel is null ? destino : QueryHelpers.AddQueryString(destino, "papel", papel);
    }
}
