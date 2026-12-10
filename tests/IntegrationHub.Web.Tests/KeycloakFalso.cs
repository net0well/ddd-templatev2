using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace IntegrationHub.Web.Tests;

// Keycloak falso no WireMock: discovery, chaves e endpoint de token do realm integrationhub. O discovery não anuncia
// PAR, então o desafio vai direto para o authorize.
public sealed class KeycloakFalso : IDisposable
{
    private const string CaminhoDoRealm = "/realms/integrationhub";
    private const string CaminhoDoToken = CaminhoDoRealm + "/protocol/openid-connect/token";
    private const string ClientDoWeb = "integrationhub-web";
    private static readonly Guid MapeamentoDoToken = Guid.Parse("3f6d2c1a-7b8e-4d5f-9a0b-1c2d3e4f5a6b");

    private WireMockServer _servidor = WireMockServer.Start();
    private readonly RSA _rsa = RSA.Create(2048);
    private readonly RsaSecurityKey _chave;

    public KeycloakFalso()
    {
        _chave = new RsaSecurityKey(_rsa) { KeyId = "chave-de-teste" };
        Mapear();
    }

    public string Authority => _servidor.Url + CaminhoDoRealm;

    public string EnderecoDeAutorizacao => Authority + "/protocol/openid-connect/auth";

    public string EnderecoDeLogout => Authority + "/protocol/openid-connect/logout";

    // Fecha a porta, como o Keycloak fora do ar.
    public void Desligar() => _servidor.Stop();

    // Volta na mesma porta, que o Web já guardou, recusando o token como no começo e sem as chamadas de antes.
    public void Religar()
    {
        var porta = _servidor.Port;
        _servidor.Dispose();
        _servidor = WireMockServer.Start(porta);
        Mapear();
    }

    // Sem id token (nulo), a resposta vem sem o campo id_token.
    public void ResponderAoToken(string accessToken, string refreshToken, string? idToken, int expiraEmSegundos, TimeSpan? atraso = null)
    {
        var corpo = new Dictionary<string, object>
        {
            ["access_token"] = accessToken,
            ["refresh_token"] = refreshToken,
            ["token_type"] = "Bearer",
            ["expires_in"] = expiraEmSegundos,
        };
        if (idToken is not null)
            corpo["id_token"] = idToken;

        var resposta = Json(200, corpo);
        if (atraso is not null)
            resposta = resposta.WithDelay(atraso.Value);

        _servidor.Given(Request.Create().WithPath(CaminhoDoToken).UsingPost())
            .WithGuid(MapeamentoDoToken)
            .RespondWith(resposta);
    }

    public void RecusarOToken() =>
        _servidor.Given(Request.Create().WithPath(CaminhoDoToken).UsingPost())
            .WithGuid(MapeamentoDoToken)
            .RespondWith(Json(400, new { error = "invalid_grant", error_description = "Token is not active" }));

    // Endpoint de token respondendo só o status pedido (401 de client recusado, 503 do Keycloak com problema).
    public void ResponderAoTokenComStatus(int status) =>
        _servidor.Given(Request.Create().WithPath(CaminhoDoToken).UsingPost())
            .WithGuid(MapeamentoDoToken)
            .RespondWith(Json(status, new { error = "erro_de_teste" }));

    // Corpo de cada chamada ao endpoint de token, já separado em campos do formulário.
    public List<Dictionary<string, string>> ChamadasAoToken() =>
        _servidor.LogEntries
            .Where(entrada => entrada.RequestMessage?.Path == CaminhoDoToken)
            .Select(entrada => QueryHelpers.ParseQuery(entrada.RequestMessage?.Body)
                .ToDictionary(campo => campo.Key, campo => campo.Value.ToString()))
            .ToList();

    // Id token como o do Keycloak, no login e na renovação: assinado pela chave do JWKS, com o emissor do realm, a
    // audiência do client do Web e os papéis em realm_access.roles.
    public string CriarIdToken(string usuario, IEnumerable<string> papeis, string? nonce = null, string audiencia = ClientDoWeb) =>
        CriarIdToken(usuario, papeis, nonce, audiencia, _chave);

    // Mesmo kid da chave do JWKS, mas outra chave: como um id token forjado.
    public string CriarIdTokenDeOutraChave(string usuario, IEnumerable<string> papeis)
    {
        using var outraChave = RSA.Create(2048);

        return CriarIdToken(usuario, papeis, null, ClientDoWeb, new RsaSecurityKey(outraChave) { KeyId = _chave.KeyId });
    }

    public void Dispose()
    {
        _servidor.Dispose();
        _rsa.Dispose();
    }

    private string CriarIdToken(string usuario, IEnumerable<string> papeis, string? nonce, string audiencia, SecurityKey chave)
    {
        var agora = TimeProvider.System.GetUtcNow();
        var claims = new Dictionary<string, object>
        {
            ["sub"] = "id-" + usuario,
            ["preferred_username"] = usuario,
            ["realm_access"] = new Dictionary<string, object> { ["roles"] = papeis.ToArray() },
        };
        if (nonce is not null)
            claims["nonce"] = nonce;

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Authority,
            Audience = audiencia,
            IssuedAt = agora.UtcDateTime,
            NotBefore = agora.UtcDateTime,
            Expires = agora.AddMinutes(5).UtcDateTime,
            Claims = claims,
            SigningCredentials = new SigningCredentials(chave, SecurityAlgorithms.RsaSha256),
        });
    }

    private void Mapear()
    {
        _servidor.Given(Request.Create().WithPath(CaminhoDoRealm + "/.well-known/openid-configuration").UsingGet())
            .RespondWith(Json(200, new Dictionary<string, string>
            {
                ["issuer"] = Authority,
                ["authorization_endpoint"] = EnderecoDeAutorizacao,
                ["token_endpoint"] = Authority + "/protocol/openid-connect/token",
                ["end_session_endpoint"] = EnderecoDeLogout,
                ["jwks_uri"] = Authority + "/protocol/openid-connect/certs",
            }));
        _servidor.Given(Request.Create().WithPath(CaminhoDoRealm + "/protocol/openid-connect/certs").UsingGet())
            .RespondWith(Json(200, new { keys = new[] { ChavePublica() } }));
        RecusarOToken();
    }

    private Dictionary<string, string> ChavePublica()
    {
        var parametros = _rsa.ExportParameters(includePrivateParameters: false);

        return new Dictionary<string, string>
        {
            ["kty"] = "RSA",
            ["use"] = "sig",
            ["alg"] = "RS256",
            ["kid"] = _chave.KeyId,
            ["n"] = Base64UrlEncoder.Encode(parametros.Modulus),
            ["e"] = Base64UrlEncoder.Encode(parametros.Exponent),
        };
    }

    private static IResponseBuilder Json(int status, object corpo) =>
        Response.Create()
            .WithStatusCode(status)
            .WithHeader("Content-Type", "application/json")
            .WithBody(JsonSerializer.Serialize(corpo));
}
