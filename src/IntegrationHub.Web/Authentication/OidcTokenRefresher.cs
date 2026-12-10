using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace IntegrationHub.Web.Authentication;

// Pede tokens novos ao Keycloak com o refresh token (grant refresh_token), no endpoint de token do discovery e com o
// client e o secret do OIDC. Só 400 e 401 são recusa (a sessão dele acabou); outro erro é o Keycloak indisponível.
public sealed class OidcTokenRefresher(IOptionsMonitor<OpenIdConnectOptions> opcoesDoOidc, TimeProvider relogio)
{
    public async Task<ResultadoRenovacao> RenovarAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var opcoes = opcoesDoOidc.Get(OpenIdConnectDefaults.AuthenticationScheme);
        if (opcoes.ConfigurationManager is null)
            throw new InvalidOperationException("O OIDC está sem o endereço do Keycloak (Autenticacao:Authority).");

        var configuracao = await opcoes.ConfigurationManager.GetConfigurationAsync(cancellationToken);
        using var corpo = new FormUrlEncodedContent(new Dictionary<string, string?>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = opcoes.ClientId,
            ["client_secret"] = opcoes.ClientSecret,
        });
        using var resposta = await opcoes.Backchannel.PostAsync(configuracao.TokenEndpoint, corpo, cancellationToken);
        if (resposta.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized)
            return new ResultadoRenovacao(SituacaoRenovacao.Recusada, null);
        if (!resposta.IsSuccessStatusCode)
            return new ResultadoRenovacao(SituacaoRenovacao.Indisponivel, null);

        var tokens = new OpenIdConnectMessage(await resposta.Content.ReadAsStringAsync(cancellationToken));
        var expiraEm = relogio.GetUtcNow().AddSeconds(int.Parse(tokens.ExpiresIn, CultureInfo.InvariantCulture));

        return new ResultadoRenovacao(
            SituacaoRenovacao.Renovada, new OidcTokens(tokens.AccessToken, tokens.RefreshToken, tokens.IdToken, expiraEm));
    }
}
