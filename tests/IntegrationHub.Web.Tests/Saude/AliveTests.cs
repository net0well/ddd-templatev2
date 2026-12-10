namespace IntegrationHub.Web.Tests.Saude;

public sealed class AliveTests(WebTeste web) : IClassFixture<WebTeste>
{
    [Fact]
    public async Task DeveResponderHealthy_QuandoChamarOAliveSemLogin()
    {
        var resultado = await web.Host.Scenario(cenario =>
        {
            cenario.Get.Url("/alive");
            cenario.StatusCodeShouldBe(200);
        });

        (await resultado.ReadAsTextAsync()).ShouldBe("Healthy");
    }
}
