using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace IntegrationHub.Bff.Authentication;

public static class AutenticacaoEndpoints
{
    public const string PaginaInicial = "/rest";

    public static IEndpointRouteBuilder MapAutenticacao(this IEndpointRouteBuilder rotas)
    {
        rotas.MapGet("/", () => TypedResults.Redirect(PaginaInicial)).AllowAnonymous();

        rotas.MapGet("/authentication/login", (string? returnUrl) => TypedResults.Challenge(
                new AuthenticationProperties { RedirectUri = DestinoLocal(returnUrl) },
                [OpenIdConnectDefaults.AuthenticationScheme]))
            .AllowAnonymous();

        // O app sai por um formulário (navegação do navegador) com o token antiforgery que recebeu em /bff/sessao: um
        // formulário do mesmo site (outro subdomínio) manda o cookie da sessão, mas não conhece o token; o de outro site
        // nem manda o cookie (SameSite=Lax). O BFF sai do cookie e leva o navegador ao logout do Keycloak, com o
        // id_token_hint só no redirecionamento; a volta leva à /rest, que leva de novo ao login.
        // Anônimo de propósito: sem a sessão do BFF (cookie vencido ou apagado), o login do Keycloak pode continuar ativo
        // e o login único traria o usuário de volta logado. Sem o id token, o Keycloak pede a ele que confirme a saída, o
        // que também segura um formulário de outro site.
        rotas.MapPost("/authentication/logout", async (HttpContext contexto, IAntiforgery antiforgery) =>
            {
                var saidaDoKeycloak = Results.SignOut(
                    new AuthenticationProperties { RedirectUri = PaginaInicial }, [OpenIdConnectDefaults.AuthenticationScheme]);
                if (contexto.User.Identity?.IsAuthenticated != true)
                    return saidaDoKeycloak;

                if (!await antiforgery.IsRequestValidAsync(contexto))
                    return Results.BadRequest();

                // Sem endereço de volta no cookie: com ele, a saída do cookie já redirecionaria para a /rest.
                await contexto.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return saidaDoKeycloak;
            })
            .AllowAnonymous();

        return rotas;
    }

    // Só caminho do próprio BFF: "//site", "/\site" e caracteres de controle levariam o navegador para fora.
    private static string DestinoLocal(string? returnUrl) =>
        returnUrl is ['/', ..] && (returnUrl.Length == 1 || returnUrl[1] is not ('/' or '\\')) && !returnUrl.Any(char.IsControl)
            ? returnUrl
            : PaginaInicial;
}
