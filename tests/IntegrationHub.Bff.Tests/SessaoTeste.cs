using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Alba;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace IntegrationHub.Bff.Tests;

// Cookie de sessão igual ao que o BFF grava depois do login, cifrado pelo próprio host: a requisição com ele passa
// pelo handler de cookie de verdade. O vencimento do access token conta a partir do relógio do host.
public static class SessaoTeste
{
    public const string AccessToken = "access-token-de-teste";
    public const string RefreshToken = "refresh-token-de-teste";
    public const string IdToken = "id-token-de-teste";

    // Papéis como o Keycloak entrega: o hub.admin é composto e traz o hub.analista; quem não tem papel do hub traz só o
    // papel padrão do realm.
    public static readonly string[] PapeisAdmin = ["hub.admin", "hub.analista"];
    public static readonly string[] PapeisAnalista = ["hub.analista"];
    public static readonly string[] SemPapelHub = ["default-roles-integrationhub"];

    public static string Cookie(IAlbaHost host, string usuario, IReadOnlyList<string> papeis) =>
        Cookie(host, usuario, papeis, TimeSpan.FromMinutes(5), RefreshToken);

    public static string Cookie(IAlbaHost host, string usuario, IReadOnlyList<string> papeis, TimeSpan accessTokenVenceEm, string refreshToken)
    {
        var opcoes = host.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var agora = host.Services.GetRequiredService<TimeProvider>().GetUtcNow();

        var identidade = new ClaimsIdentity(
            [new Claim("sub", "id-" + usuario), new Claim("preferred_username", usuario), .. papeis.Select(papel => new Claim("role", papel))],
            "OpenIdConnect", "preferred_username", "role");
        var propriedades = new AuthenticationProperties { IssuedUtc = agora, ExpiresUtc = agora.AddHours(1) };
        propriedades.StoreTokens(
        [
            new AuthenticationToken { Name = "access_token", Value = AccessToken },
            new AuthenticationToken { Name = "refresh_token", Value = refreshToken },
            new AuthenticationToken { Name = "id_token", Value = IdToken },
            new AuthenticationToken { Name = "token_type", Value = "Bearer" },
            new AuthenticationToken { Name = "expires_at", Value = agora.Add(accessTokenVenceEm).ToString("o", CultureInfo.InvariantCulture) },
        ]);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identidade), propriedades, CookieAuthenticationDefaults.AuthenticationScheme);

        return $"{opcoes.Cookie.Name}={opcoes.TicketDataFormat.Protect(ticket)}";
    }

    // Token antiforgery do logout como o app recebe em /bff/sessao, com o cookie que o acompanha no navegador.
    public static async Task<(string Cookie, string Token)> AntiforgeryAsync(IAlbaHost host, string sessao)
    {
        var resultado = await host.Scenario(cenario =>
        {
            cenario.Get.Url("/bff/sessao");
            cenario.WithRequestHeader(HeaderNames.Cookie, sessao);
            cenario.StatusCodeShouldBe(200);
        });
        using var json = JsonDocument.Parse(await resultado.ReadAsTextAsync());
        var cookie = SetCookieHeaderValue.ParseList(resultado.Context.Response.Headers.SetCookie)
            .Single(item => item.Name.ToString().StartsWith(".AspNetCore.Antiforgery.", StringComparison.Ordinal));

        return ($"{cookie.Name}={cookie.Value}", json.RootElement.GetProperty("tokenAntiforgery").GetString()!);
    }
}
