using System.Security.Claims;
using System.Text.Json;
using IntegrationHub.Application.Common.Lifetimes;
using Microsoft.AspNetCore.Authentication;

namespace IntegrationHub.Api.Authorization;

// O Keycloak manda os papéis do realm em realm_access.roles; as policies procuram uma claim role por papel.
public sealed class KeycloakRolesClaimsTransformation : IClaimsTransformation, IInjectTransient
{
    private const string ClaimDosPapeisDoRealm = "realm_access";
    private const string ClaimDoPapel = "role";

    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity identidade || identidade.FindFirst(ClaimDosPapeisDoRealm) is not { } papeisDoRealm)
            return Task.FromResult(principal);

        using var json = JsonDocument.Parse(papeisDoRealm.Value);
        if (!json.RootElement.TryGetProperty("roles", out var papeis) || papeis.ValueKind != JsonValueKind.Array)
            return Task.FromResult(principal);

        // A transformação pode rodar mais de uma vez na mesma requisição; papel que já virou claim não é repetido.
        foreach (var papel in papeis.EnumerateArray().Select(p => p.GetString()).OfType<string>())
        {
            if (!identidade.HasClaim(ClaimDoPapel, papel))
                identidade.AddClaim(new Claim(ClaimDoPapel, papel));
        }

        return Task.FromResult(principal);
    }
}
