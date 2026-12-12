using System.Security.Claims;
using IntegrationHub.Bff.Authentication;

namespace IntegrationHub.Bff.Tests.Authentication;

public sealed class KeycloakRolesClaimsTests
{
    [Fact]
    public void DeveCriarUmaClaimRolePorPapel_QuandoOIdTokenTrouxerPapeis()
    {
        var identidade = Identidade(new Claim("realm_access", """{"roles":["hub.admin","hub.analista"]}""", "JSON"));

        KeycloakRolesClaims.Adicionar(identidade);

        Papeis(identidade).ShouldBe(["hub.admin", "hub.analista"]);
        new ClaimsPrincipal(identidade).IsInRole("hub.admin").ShouldBeTrue();
    }

    [Fact]
    public void DeveNaoCriarClaimRole_QuandoOIdTokenNaoTrouxerPapeis()
    {
        var semClaim = Identidade();
        var semPapeis = Identidade(new Claim("realm_access", "{}", "JSON"));
        var listaVazia = Identidade(new Claim("realm_access", """{"roles":[]}""", "JSON"));

        KeycloakRolesClaims.Adicionar(semClaim);
        KeycloakRolesClaims.Adicionar(semPapeis);
        KeycloakRolesClaims.Adicionar(listaVazia);

        Papeis(semClaim).ShouldBeEmpty();
        Papeis(semPapeis).ShouldBeEmpty();
        Papeis(listaVazia).ShouldBeEmpty();
        new ClaimsPrincipal(semClaim).IsInRole("hub.admin").ShouldBeFalse();
    }

    [Fact]
    public void DeveNaoRepetirOPapel_QuandoAClaimJaExistir()
    {
        var identidade = Identidade(
            new Claim("realm_access", """{"roles":["hub.admin","hub.analista","hub.admin"]}""", "JSON"),
            new Claim("role", "hub.analista"));

        KeycloakRolesClaims.Adicionar(identidade);
        KeycloakRolesClaims.Adicionar(identidade);

        Papeis(identidade).ShouldBe(["hub.analista", "hub.admin"], ignoreOrder: true);
    }

    private static ClaimsIdentity Identidade(params Claim[] claims) =>
        new(claims, "teste", "preferred_username", "role");

    private static List<string> Papeis(ClaimsIdentity identidade) =>
        identidade.FindAll("role").Select(claim => claim.Value).ToList();
}
