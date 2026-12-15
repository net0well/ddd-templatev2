using System.Security.Claims;
using System.Text.Json;
using Alba;
using IntegrationHub.Api.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class AutenticacaoTests(AppTeste app, Infraestrutura infraestrutura) : IClassFixture<AppTeste>
{
    [Fact]
    public async Task DeveSubirEResponder401_QuandoOKeycloakEstiverForaDoAr()
    {
        await using var producao = await IniciarSemAjustesDeTesteAsync();

        var alive = await producao.Scenario(cenario =>
        {
            cenario.Get.Url("/alive");
            cenario.StatusCodeShouldBe(200);
        });
        var semToken = await producao.Scenario(cenario =>
        {
            cenario.Get.Url("/api/v1/status");
            cenario.StatusCodeShouldBe(401);
        });
        var comToken = await producao.Scenario(cenario =>
        {
            cenario.Get.Url("/api/v1/status");
            cenario.WithBearerToken(TokenTeste.Gerar("usuario-1", ["hub.admin"]));
            cenario.StatusCodeShouldBe(401);
        });

        (await alive.ReadAsTextAsync()).ShouldBe("Healthy");
        (await semToken.ReadAsJsonAsync<JsonElement>()).GetProperty("codigo").GetString().ShouldBe("comum.nao_autenticado");
        (await comToken.ReadAsJsonAsync<JsonElement>()).GetProperty("codigo").GetString().ShouldBe("comum.nao_autenticado");
    }

    [Fact]
    public async Task DeveExigirHttpsNosMetadados_QuandoOAmbienteNaoForDevelopment()
    {
        await using var producao = await IniciarSemAjustesDeTesteAsync();

        var opcoes = producao.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);

        opcoes.RequireHttpsMetadata.ShouldBeTrue();
        opcoes.IncludeErrorDetails.ShouldBeFalse();
    }

    // Host de produção sem os ajustes do AppTeste: valida o token pelo Keycloak de verdade, que aqui não responde.
    private async Task<IAlbaHost> IniciarSemAjustesDeTesteAsync() =>
        await AlbaHost.For<Program>(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:integrationhub-db", infraestrutura.ConnectionStringDoPostgres);
            builder.UseSetting("ConnectionStrings:rabbitmq", infraestrutura.ConnectionStringDoRabbitMq);
            builder.UseSetting("Autenticacao:Authority", "https://127.0.0.1:1/realms/integrationhub");
            builder.UseSetting("Autenticacao:Audience", TokenTeste.Audience);
            builder.UseSetting("Identidade:Keycloak:UrlBase", "https://127.0.0.1:1");
            builder.UseSetting("Identidade:Keycloak:ClientSecret", "segredo-de-teste");
            builder.UseSetting("Conectores:Salesforce:UrlDoDominio", "https://127.0.0.1:1");
            builder.UseSetting("Conectores:Salesforce:ClientId", "client-id-de-teste");
            builder.UseSetting("Conectores:Salesforce:ClientSecret", "segredo-de-teste");
            builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", infraestrutura.EnderecoDoColetorDeTelemetria);
            builder.UseSetting("OTEL_EXPORTER_OTLP_PROTOCOL", "http/protobuf");
        });

    [Fact]
    public async Task DeveOmitirOMotivoDaRecusa_QuandoOAmbienteNaoForDevelopment()
    {
        await using var producao = await AppTeste.IniciarAsync(infraestrutura, builder => builder.UseEnvironment("Production"));
        var vencido = TokenTeste.Gerar("usuario-1", ["hub.analista"], validade: TimeSpan.FromMinutes(-10));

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
            TokenTeste.Gerar("usuario-1", ["hub.analista"], chave: outraChave),
            TokenTeste.Gerar("usuario-1", ["hub.analista"], validade: TimeSpan.FromMinutes(-10)),
            TokenTeste.Gerar("usuario-1", ["hub.analista"], audience: "outra-api")
        ];

        var valido = await app.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/teste/autenticado");
            cenario.WithBearerToken(TokenTeste.Gerar("usuario-1", ["hub.analista"]));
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
                new Claim("realm_access", """{"roles":["hub.admin","hub.analista"]}""", JsonClaimValueTypes.Json)
            ],
            "Bearer", "preferred_username", "role");

        var primeira = await transformacao.TransformAsync(new ClaimsPrincipal(identidade));
        var segunda = await transformacao.TransformAsync(primeira);

        transformacao.ShouldBeOfType<KeycloakRolesClaimsTransformation>();
        segunda.FindAll("role").Select(claim => claim.Value).ShouldBe(["hub.admin", "hub.analista"]);
        segunda.IsInRole("hub.admin").ShouldBeTrue();
    }
}
