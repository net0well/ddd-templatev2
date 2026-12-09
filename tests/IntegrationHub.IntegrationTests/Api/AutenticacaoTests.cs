using System.Security.Claims;
using System.Text.Json;
using IntegrationHub.Api.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class AutenticacaoTests(AppDeTeste app, Infraestrutura infraestrutura) : IClassFixture<AppDeTeste>
{
    [Fact]
    public async Task DeveOmitirOMotivoDaRecusa_QuandoOAmbienteNaoForDevelopment()
    {
        await using var producao = await AppDeTeste.IniciarAsync(infraestrutura, builder => builder.UseEnvironment("Production"));
        var vencido = TokenDeTeste.Gerar("usuario-1", ["crm.leitura"], validade: TimeSpan.FromMinutes(-10));

        var noDesenvolvimento = await app.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/teste/autenticado");
            cenario.WithBearerToken(vencido);
            cenario.StatusCodeShouldBe(401);
        });
        var naProducao = await producao.Scenario(cenario =>
        {
            cenario.Get.Url("/teste/autenticado");
            cenario.WithBearerToken(vencido);
            cenario.StatusCodeShouldBe(401);
        });

        noDesenvolvimento.Context.Response.Headers.WWWAuthenticate.ToString().ShouldContain("error=");
        naProducao.Context.Response.Headers.WWWAuthenticate.ToString().ShouldBe("Bearer");
    }

    [Fact]
    public async Task DeveResponder401_QuandoOTokenForInvalidoVencidoOuDeOutraAudience()
    {
        var outraChave = new SymmetricSecurityKey("outra-chave-que-o-host-de-teste-nao-conhece-1234"u8.ToArray());
        string[] tokensRecusados =
        [
            TokenDeTeste.Gerar("usuario-1", ["crm.leitura"], chave: outraChave),
            TokenDeTeste.Gerar("usuario-1", ["crm.leitura"], validade: TimeSpan.FromMinutes(-10)),
            TokenDeTeste.Gerar("usuario-1", ["crm.leitura"], audience: "outra-api")
        ];

        var valido = await app.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/teste/autenticado");
            cenario.WithBearerToken(TokenDeTeste.Gerar("usuario-1", ["crm.leitura"]));
            cenario.StatusCodeShouldBe(200);
        });
        var recusados = new List<JsonElement>();
        foreach (var token in tokensRecusados)
        {
            var resultado = await app.Host.Scenario(cenario =>
            {
                cenario.Get.Url("/teste/autenticado");
                cenario.WithBearerToken(token);
                cenario.StatusCodeShouldBe(401);
            });
            recusados.Add(await resultado.ReadAsJsonAsync<JsonElement>());
        }

        (await valido.ReadAsTextAsync()).ShouldBe("usuario-1");
        recusados.Count.ShouldBe(3);
        recusados.ShouldAllBe(problema => problema.GetProperty("codigo").GetString() == "comum.nao_autenticado");
    }

    [Fact]
    public async Task DeveCriarUmaClaimPorPapelSemRepetir_QuandoTransformarDuasVezes()
    {
        var transformacao = app.Host.Services.GetRequiredService<IClaimsTransformation>();
        var identidade = new ClaimsIdentity(
            [
                new Claim("sub", "usuario-1"),
                new Claim("realm_access", """{"roles":["crm.leitura","hub.admin"]}""", JsonClaimValueTypes.Json)
            ],
            "Bearer", "preferred_username", "role");

        var primeira = await transformacao.TransformAsync(new ClaimsPrincipal(identidade));
        var segunda = await transformacao.TransformAsync(primeira);

        transformacao.ShouldBeOfType<KeycloakRolesClaimsTransformation>();
        segunda.FindAll("role").Select(claim => claim.Value).ShouldBe(["crm.leitura", "hub.admin"]);
        segunda.IsInRole("hub.admin").ShouldBeTrue();
    }
}
