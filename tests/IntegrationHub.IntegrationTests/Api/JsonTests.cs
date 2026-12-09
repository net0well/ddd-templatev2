using System.Text.Json;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class JsonTests(AppDeTeste app) : IClassFixture<AppDeTeste>
{
    [Fact]
    public async Task DeveUsarCamelCaseEnumTextoENulo_QuandoSerializarUmaResposta()
    {
        var resultado = await app.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/teste/json");
            cenario.WithBearerToken(TokenDeTeste.Gerar("usuario-1", []));
            cenario.StatusCodeShouldBe(200);
        });

        using var json = JsonDocument.Parse(await resultado.ReadAsTextAsync());
        var propriedades = json.RootElement.EnumerateObject().ToList();
        propriedades.Select(propriedade => propriedade.Name).ShouldBe(["nomeCompleto", "ultimoErro", "finalizadoEm"]);
        propriedades[0].Value.GetString().ShouldBe("Exemplo de resposta");
        propriedades[1].Value.GetString().ShouldBe("RejeitadoPeloCrm");
        propriedades[2].Value.ValueKind.ShouldBe(JsonValueKind.Null);
    }
}
