using System.Security.Claims;
using System.Text.Json;

namespace IntegrationHub.Web.Authentication;

// O Keycloak manda os papéis do realm em realm_access.roles; as policies procuram uma claim role por papel.
public static class KeycloakRolesClaims
{
    public const string ClaimDoPapel = "role";

    private const string ClaimDosPapeisDoRealm = "realm_access";

    public static void Adicionar(ClaimsIdentity identidade)
    {
        if (identidade.FindFirst(ClaimDosPapeisDoRealm) is not { } papeisDoRealm)
            return;

        using var json = JsonDocument.Parse(papeisDoRealm.Value);
        if (!json.RootElement.TryGetProperty("roles", out var papeis) || papeis.ValueKind != JsonValueKind.Array)
            return;

        foreach (var papel in papeis.EnumerateArray().Select(p => p.GetString()).OfType<string>())
        {
            if (!identidade.HasClaim(ClaimDoPapel, papel))
                identidade.AddClaim(new Claim(ClaimDoPapel, papel));
        }
    }
}
