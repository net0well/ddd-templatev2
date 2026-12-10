using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace IntegrationHub.Bff.Authentication;

// A cada requisição com sessão: faltando menos de 60 s para o access token vencer, renova e regrava o cookie com os
// tokens novos e com os papéis do id token renovado, que já valem nesta requisição. Se o Keycloak recusar, ou o id token
// vier ausente, inválido ou de outro usuário (outro sub), a sessão local acaba; se ele estiver indisponível, a sessão
// segue com os tokens que tem e a requisição seguinte tenta de novo.
public sealed class CookieOidcRefresher(OidcTokenRefresher renovador, TimeProvider relogio)
{
    private const string ClaimDoUsuario = "sub";
    private static readonly TimeSpan JanelaDeRenovacao = TimeSpan.FromSeconds(60);
    private static readonly ResultadoRenovacao SemRefreshToken = new(SituacaoRenovacao.Recusada, null);

    public async Task ValidarAsync(CookieValidatePrincipalContext contexto)
    {
        var venceEm = contexto.Properties.GetTokenValue("expires_at");
        if (venceEm is null || DateTimeOffset.Parse(venceEm, CultureInfo.InvariantCulture) - relogio.GetUtcNow() >= JanelaDeRenovacao)
            return;

        var refreshToken = contexto.Properties.GetTokenValue("refresh_token");
        var renovacao = refreshToken is null ? SemRefreshToken : await renovador.RenovarAsync(refreshToken, contexto.HttpContext.RequestAborted);
        if (renovacao.Situacao == SituacaoRenovacao.Indisponivel)
            return;

        if (renovacao is not { Tokens: { } tokens, Identidade: { } identidade }
            || identidade.FindFirst(ClaimDoUsuario)?.Value is not { } usuario
            || usuario != contexto.Principal?.FindFirst(ClaimDoUsuario)?.Value)
        {
            contexto.RejectPrincipal();
            await contexto.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        contexto.ReplacePrincipal(new ClaimsPrincipal(identidade));
        contexto.Properties.UpdateTokenValue("access_token", tokens.AccessToken);
        if (tokens.RefreshToken is not null)
            contexto.Properties.UpdateTokenValue("refresh_token", tokens.RefreshToken);
        contexto.Properties.UpdateTokenValue("id_token", tokens.IdToken);
        contexto.Properties.UpdateTokenValue("expires_at", tokens.ExpiraEm.ToString("o", CultureInfo.InvariantCulture));
        contexto.ShouldRenew = true;
    }
}
