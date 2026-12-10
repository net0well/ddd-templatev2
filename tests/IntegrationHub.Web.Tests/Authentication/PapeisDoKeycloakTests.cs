using System.Security.Claims;
using IntegrationHub.Web.Authentication;

namespace IntegrationHub.Web.Tests.Authentication;

public sealed class PapeisDoKeycloakTests
{
    [Fact]
    public void DeveCriarUmaClaimRolePorPapel_QuandoOIdTokenTrouxerPapeis()
    {
        var identidade = Identidade(new Claim("realm_access", """{"roles":["crm.leitura","hub.admin"]}""", "JSON"));

        PapeisDoKeycloak.Adicionar(identidade);

        Papeis(identidade).ShouldBe(["crm.leitura", "hub.admin"]);
        new ClaimsPrincipal(identidade).IsInRole("hub.admin").ShouldBeTrue();
    }

    [Fact]
    public void DeveNaoCriarClaimRole_QuandoOIdTokenNaoTrouxerPapeis()
    {
        var semClaim = Identidade();
        var semPapeis = Identidade(new Claim("realm_access", "{}", "JSON"));
        var listaVazia = Identidade(new Claim("realm_access", """{"roles":[]}""", "JSON"));

        PapeisDoKeycloak.Adicionar(semClaim);
        PapeisDoKeycloak.Adicionar(semPapeis);
        PapeisDoKeycloak.Adicionar(listaVazia);

        Papeis(semClaim).ShouldBeEmpty();
        Papeis(semPapeis).ShouldBeEmpty();
        Papeis(listaVazia).ShouldBeEmpty();
        new ClaimsPrincipal(semClaim).IsInRole("hub.admin").ShouldBeFalse();
    }

    [Fact]
    public void DeveNaoRepetirOPapel_QuandoAClaimJaExistir()
    {
        var identidade = Identidade(
            new Claim("realm_access", """{"roles":["hub.admin","crm.leitura","hub.admin"]}""", "JSON"),
            new Claim("role", "crm.leitura"));

        PapeisDoKeycloak.Adicionar(identidade);
        PapeisDoKeycloak.Adicionar(identidade);

        Papeis(identidade).ShouldBe(["crm.leitura", "hub.admin"], ignoreOrder: true);
    }

    private static ClaimsIdentity Identidade(params Claim[] claims) =>
        new(claims, "teste", "preferred_username", "role");

    private static List<string> Papeis(ClaimsIdentity identidade) =>
        identidade.FindAll("role").Select(claim => claim.Value).ToList();
}
