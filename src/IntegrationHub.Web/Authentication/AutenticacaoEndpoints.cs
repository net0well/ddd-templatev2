using Microsoft.AspNetCore.Antiforgery;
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

        // O app sai por um formulário (navegação do navegador) com o token antiforgery que recebeu em /bff/sessao: um
        // formulário de outro site manda o cookie da sessão, mas não conhece o token. O Web sai do cookie e leva o
        // navegador ao logout do Keycloak, com o id_token_hint só no redirecionamento; a volta leva à /rest, que leva de
        // novo ao login.
        rotas.MapPost("/authentication/logout", async (HttpContext contexto, IAntiforgery antiforgery) =>
            {
                if (!await antiforgery.IsRequestValidAsync(contexto))
                    return Results.BadRequest();

                // Sem endereço de volta no cookie: com ele, a saída do cookie já redirecionaria para a /rest.
                await contexto.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return Results.SignOut(
                    new AuthenticationProperties { RedirectUri = PaginaInicial }, [OpenIdConnectDefaults.AuthenticationScheme]);
            })
            .RequireAuthorization();

        return rotas;
    }

    // Só caminho do próprio Web: "//site", "/\site" e caracteres de controle levariam o navegador para fora.
    private static string DestinoLocal(string? returnUrl) =>
        returnUrl is ['/', ..] && (returnUrl.Length == 1 || returnUrl[1] is not ('/' or '\\')) && !returnUrl.Any(char.IsControl)
            ? returnUrl
            : PaginaInicial;
}
