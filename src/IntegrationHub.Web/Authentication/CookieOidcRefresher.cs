using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace IntegrationHub.Web.Authentication;

// A cada requisição com sessão: faltando menos de 60 s para o access token vencer, renova e regrava o cookie com os
// tokens novos (os papéis valem a partir do próximo login). Se o Keycloak recusar, a sessão local acaba; se ele estiver
// indisponível, a sessão segue com os tokens que tem e a requisição seguinte tenta de novo.
public sealed class CookieOidcRefresher(OidcTokenRefresher renovador, TimeProvider relogio)
{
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

        if (renovacao.Tokens is not { } tokens)
        {
            contexto.RejectPrincipal();
            await contexto.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        contexto.Properties.UpdateTokenValue("access_token", tokens.AccessToken);
        if (tokens.RefreshToken is not null)
            contexto.Properties.UpdateTokenValue("refresh_token", tokens.RefreshToken);
        if (tokens.IdToken is not null)
            contexto.Properties.UpdateTokenValue("id_token", tokens.IdToken);
        contexto.Properties.UpdateTokenValue("expires_at", tokens.ExpiraEm.ToString("o", CultureInfo.InvariantCulture));
        contexto.ShouldRenew = true;
    }
}
