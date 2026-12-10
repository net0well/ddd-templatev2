using System.Globalization;
using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace IntegrationHub.Bff.Authentication;

// Pede tokens novos ao Keycloak com o refresh token (grant refresh_token), no endpoint de token do discovery e com o
// client e o secret do OIDC. Só 400 e 401 são recusa (a sessão dele acabou); outro erro é o Keycloak indisponível.
// Id token ausente ou inválido na resposta também é recusa; o válido traz os papéis atuais da sessão.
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
        if (await ValidarIdTokenAsync(opcoes, configuracao, tokens.IdToken) is not { } identidade)
            return new ResultadoRenovacao(SituacaoRenovacao.Recusada, null);

        var expiraEm = relogio.GetUtcNow().AddSeconds(int.Parse(tokens.ExpiresIn, CultureInfo.InvariantCulture));

        return new ResultadoRenovacao(
            SituacaoRenovacao.Renovada, new OidcTokens(tokens.AccessToken, tokens.RefreshToken, tokens.IdToken, expiraEm), identidade);
    }

    // Valida como no login: assinatura pelas chaves do Keycloak, emissor, audiência do client e validade. Sem o validador
    // de protocolo do login, que lança exceção: o id token vem direto do endpoint de token, por TLS e com o client
    // autenticado.
    private static async Task<ClaimsIdentity?> ValidarIdTokenAsync(
        OpenIdConnectOptions opcoes, OpenIdConnectConfiguration configuracao, string? idToken)
    {
        if (string.IsNullOrEmpty(idToken))
            return null;

        var parametros = opcoes.TokenValidationParameters.Clone();
        if (opcoes.ConfigurationManager is BaseConfigurationManager gerenciador)
        {
            parametros.ConfigurationManager = gerenciador;
        }
        else
        {
            parametros.ValidIssuer = configuracao.Issuer;
            parametros.IssuerSigningKeys = configuracao.SigningKeys;
        }

        var validacao = await opcoes.TokenHandler.ValidateTokenAsync(idToken, parametros);
        if (!validacao.IsValid)
            return null;

        KeycloakRolesClaims.Adicionar(validacao.ClaimsIdentity);

        return validacao.ClaimsIdentity;
    }
}
