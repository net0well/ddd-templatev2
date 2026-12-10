namespace IntegrationHub.Bff.Tests.Saude;

public sealed class AliveTests(BffTeste bff) : IClassFixture<BffTeste>
{
    [Fact]
    public async Task DeveResponderHealthy_QuandoChamarOAliveSemLogin()
    {
        var resultado = await bff.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/alive");
            cenario.StatusCodeShouldBe(200);
        });

        (await resultado.ReadAsTextAsync()).ShouldBe("Healthy");
    }
}
