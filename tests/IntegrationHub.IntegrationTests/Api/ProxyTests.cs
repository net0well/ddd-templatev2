using System.Net;
using System.Text.Json;
using Alba;
using Microsoft.AspNetCore.Hosting;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class ProxyTests(Infraestrutura infraestrutura)
{
    [Fact]
    public async Task DeveTratarComoHttps_QuandoOProxyConfiavelMandarForwardedProto()
    {
        await using var host = await IniciarAsync(redeConfiavel: "10.0.0.0/8");

        var requisicao = await RequisicaoPeloProxyAsync(host, ipDoProxy: "10.1.2.3");

        requisicao.GetProperty("esquema").GetString().ShouldBe("https");
        requisicao.GetProperty("ipDoCliente").GetString().ShouldBe("203.0.113.7");
    }

    [Fact]
    public async Task DeveIgnorarForwardedProto_QuandoVierDeForaDoProxyConfiavel()
    {
        await using var comRede = await IniciarAsync(redeConfiavel: "10.0.0.0/8");
        await using var semRede = await IniciarAsync(redeConfiavel: null);

        var deForaDaRede = await RequisicaoPeloProxyAsync(comRede, ipDoProxy: "192.0.2.10");
        var semRedeConfigurada = await RequisicaoPeloProxyAsync(semRede, ipDoProxy: "10.1.2.3");

        deForaDaRede.GetProperty("esquema").GetString().ShouldBe("http");
        deForaDaRede.GetProperty("ipDoCliente").GetString().ShouldBe("192.0.2.10");
        semRedeConfigurada.GetProperty("esquema").GetString().ShouldBe("http");
        semRedeConfigurada.GetProperty("ipDoCliente").GetString().ShouldBe("10.1.2.3");
    }

    private Task<IAlbaHost> IniciarAsync(string? redeConfiavel) =>
        AppDeTeste.IniciarAsync(infraestrutura, builder =>
        {
            if (redeConfiavel is not null)
                builder.UseSetting("Seguranca:ProxyConfiavel:Redes:0", redeConfiavel);
        });

    private static async Task<JsonElement> RequisicaoPeloProxyAsync(IAlbaHost host, string ipDoProxy)
    {
        var resultado = await host.Scenario(cenario =>
        {
            cenario.Get.Url("/teste/requisicao");
            cenario.ConfigureHttpContext(contexto => contexto.Connection.RemoteIpAddress = IPAddress.Parse(ipDoProxy));
            cenario.WithRequestHeader("X-Forwarded-Proto", "https");
            cenario.WithRequestHeader("X-Forwarded-For", "203.0.113.7");
            cenario.WithBearerToken(TokenDeTeste.Gerar("usuario-1", []));
            cenario.StatusCodeShouldBe(200);
        });

        return await resultado.ReadAsJsonAsync<JsonElement>();
    }
}
