using Alba;
using Microsoft.AspNetCore.Hosting;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class CorsTests(Infraestrutura infraestrutura)
{
    private const string OrigemListada = "https://web.integrationhub.teste";

    [Fact]
    public async Task DeveDevolverAOrigem_QuandoOPreflightVierDeOrigemListada()
    {
        await using var host = await IniciarAsync();

        var resultado = await PreflightAsync(host, OrigemListada);

        resultado.Context.Response.Headers.AccessControlAllowOrigin.ToString().ShouldBe(OrigemListada);
    }

    [Fact]
    public async Task DeveOmitirAOrigem_QuandoOPreflightVierDeOrigemNaoListada()
    {
        await using var host = await IniciarAsync();

        var resultado = await PreflightAsync(host, "https://site-desconhecido.teste");

        resultado.Context.Response.Headers.ContainsKey("Access-Control-Allow-Origin").ShouldBeFalse();
    }

    private Task<IAlbaHost> IniciarAsync() =>
        AppDeTeste.IniciarAsync(infraestrutura, builder =>
        {
            builder.UseSetting("Seguranca:Cors:Origens:0", OrigemListada);
            builder.UseSetting("Seguranca:Cors:Origens:1", "https://outra-origem.integrationhub.teste");
        });

    private static Task<IScenarioResult> PreflightAsync(IAlbaHost host, string origem) =>
        host.Scenario(cenario =>
        {
            cenario.Options.Url("/teste/sem-politica");
            cenario.WithRequestHeader("Origin", origem);
            cenario.WithRequestHeader("Access-Control-Request-Method", "GET");
            cenario.WithRequestHeader("Access-Control-Request-Headers", "authorization");
            cenario.StatusCodeShouldBe(204);
        });
}
