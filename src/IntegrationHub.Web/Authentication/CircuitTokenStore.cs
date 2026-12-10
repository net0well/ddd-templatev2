using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace IntegrationHub.Web.Authentication;

// Um por circuito (scoped). Copia os tokens da sessão do HttpContext uma única vez, no início do circuito, porque o que
// se lê dele depois não se atualiza; daí em diante renova em memória. Nulo quando o Keycloak recusa: a sessão acabou.
// Nulo também quando os papéis do id token renovado diferem dos da sessão: o circuito ficou com os papéis do começo, e
// o login novo traz os atuais. Com o Keycloak indisponível, devolve o token que tem (a Api recusa o vencido) e tenta
// renovar na chamada seguinte.
public sealed class CircuitTokenStore(IHttpContextAccessor acessoAoHttp, OidcTokenRefresher renovador, TimeProvider relogio)
{
    private static readonly TimeSpan JanelaDeRenovacao = TimeSpan.FromSeconds(60);
    private static readonly ResultadoRenovacao SemRefreshToken = new(SituacaoRenovacao.Recusada, null);

    // Sem Dispose: o circuito pode terminar com uma renovação esperando o Keycloak, e o Release dela viria depois.
    private readonly SemaphoreSlim _umaChamadaPorVez = new(1, 1);
    private bool _copiados;
    private string? _accessToken;
    private string? _refreshToken;
    private DateTimeOffset _venceEm;
    private HashSet<string> _papeis = [];

    public async Task<string?> ObterAccessTokenAsync(CancellationToken cancellationToken)
    {
        await _umaChamadaPorVez.WaitAsync(cancellationToken);
        try
        {
            if (!_copiados)
                await CopiarDaSessaoAsync();

            if (_accessToken is not null && _venceEm - relogio.GetUtcNow() < JanelaDeRenovacao)
                await RenovarAsync(cancellationToken);

            return _accessToken;
        }
        finally
        {
            _umaChamadaPorVez.Release();
        }
    }

    private async Task CopiarDaSessaoAsync()
    {
        _copiados = true;
        if (acessoAoHttp.HttpContext is not { } contexto)
            return;

        var sessao = await contexto.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        if (!sessao.Succeeded)
            return;

        var venceEm = sessao.Properties.GetTokenValue("expires_at");
        _accessToken = sessao.Properties.GetTokenValue("access_token");
        _refreshToken = sessao.Properties.GetTokenValue("refresh_token");
        _venceEm = venceEm is null ? DateTimeOffset.MaxValue : DateTimeOffset.Parse(venceEm, CultureInfo.InvariantCulture);
        _papeis = Papeis(sessao.Principal.Claims);
    }

    private async Task RenovarAsync(CancellationToken cancellationToken)
    {
        var renovacao = _refreshToken is null ? SemRefreshToken : await renovador.RenovarAsync(_refreshToken, cancellationToken);
        if (renovacao.Situacao == SituacaoRenovacao.Indisponivel)
            return;

        if (renovacao is not { Tokens: { } tokens, Identidade: { } identidade } || !_papeis.SetEquals(Papeis(identidade.Claims)))
        {
            _accessToken = null;
            _refreshToken = null;
            return;
        }

        _accessToken = tokens.AccessToken;
        _refreshToken = tokens.RefreshToken ?? _refreshToken;
        _venceEm = tokens.ExpiraEm;
    }

    private static HashSet<string> Papeis(IEnumerable<Claim> claims) =>
        claims.Where(claim => claim.Type == KeycloakRolesClaims.ClaimDoPapel).Select(claim => claim.Value).ToHashSet();
}
