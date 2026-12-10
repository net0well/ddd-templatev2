using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace IntegrationHub.Web.Authentication;

// Um por circuito (scoped). Copia os tokens da sessão do HttpContext uma única vez, no início do circuito, porque o que
// se lê dele depois não se atualiza; daí em diante renova em memória. Nulo quando o Keycloak recusa: a sessão acabou.
public sealed class CircuitTokenStore(IHttpContextAccessor acessoAoHttp, OidcTokenRefresher renovador, TimeProvider relogio)
{
    private static readonly TimeSpan JanelaDeRenovacao = TimeSpan.FromSeconds(60);

    // Sem Dispose: o circuito pode terminar com uma renovação esperando o Keycloak, e o Release dela viria depois.
    private readonly SemaphoreSlim _umaChamadaPorVez = new(1, 1);
    private bool _copiados;
    private string? _accessToken;
    private string? _refreshToken;
    private DateTimeOffset _venceEm;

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
    }

    private async Task RenovarAsync(CancellationToken cancellationToken)
    {
        var tokens = _refreshToken is null ? null : await renovador.RenovarAsync(_refreshToken, cancellationToken);
        if (tokens is null)
        {
            _accessToken = null;
            _refreshToken = null;
            return;
        }

        _accessToken = tokens.AccessToken;
        _refreshToken = tokens.RefreshToken ?? _refreshToken;
        _venceEm = tokens.ExpiraEm;
    }
}
