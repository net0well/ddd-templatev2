using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace IntegrationHub.IntegrationTests.Api;

// Tokens no formato do Keycloak, assinados por uma chave que só o host de teste conhece.
public static class TokenTeste
{
    public const string Emissor = "https://keycloak.teste/realms/integrationhub";
    public const string Audience = "integrationhub-api";

    public static readonly SymmetricSecurityKey Chave = new(Encoding.UTF8.GetBytes("chave-de-teste-do-integrationhub-so-para-os-testes"));

    public static string Gerar(
        string sub,
        IEnumerable<string> papeis,
        string audience = Audience,
        SecurityKey? chave = null,
        TimeSpan? validade = null,
        string? nome = null,
        string? nomeCompleto = null)
    {
        var expiraEm = TimeProvider.System.GetUtcNow().UtcDateTime + (validade ?? TimeSpan.FromMinutes(5));
        var descritor = new SecurityTokenDescriptor
        {
            Issuer = Emissor,
            Audience = audience,
            IssuedAt = expiraEm.AddHours(-1),
            NotBefore = expiraEm.AddHours(-1),
            Expires = expiraEm,
            SigningCredentials = new SigningCredentials(chave ?? Chave, SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = sub,
                ["preferred_username"] = nome ?? sub,
                ["realm_access"] = new Dictionary<string, object> { ["roles"] = papeis.ToArray() }
            }
        };

        // O claim name é o nome completo, que o mapper "full name" do Keycloak põe no token.
        if (nomeCompleto is not null)
            descritor.Claims["name"] = nomeCompleto;

        return new JsonWebTokenHandler().CreateToken(descritor);
    }
}
