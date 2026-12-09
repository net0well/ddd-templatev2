using System.Collections.Concurrent;
using Alba;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using WireMock;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace IntegrationHub.IntegrationTests.Api;

public sealed class TelemetriaTests(Infraestrutura infraestrutura)
{
    private static readonly string[] Sinais = ["/v1/logs", "/v1/metrics", "/v1/traces"];

    [Fact]
    public async Task DeveRegistrarOServicoIntegrationhubApi_QuandoMontarATelemetria()
    {
        // Coletor OTLP só deste teste, no lugar do coletor comum dos hosts de teste.
        var envios = new ConcurrentQueue<(string Caminho, byte[] Corpo)>();
        using var coletor = WireMockServer.Start();
        coletor.Given(Request.Create().WithPath("/v1/*").UsingPost())
            .RespondWith(Response.Create().WithCallback(requisicao =>
            {
                envios.Enqueue((requisicao.Path, requisicao.BodyAsBytes ?? []));
                return new ResponseMessage { StatusCode = 200 };
            }));
        await using var host = await AppDeTeste.IniciarAsync(infraestrutura, builder =>
            builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", coletor.Url));

        await host.Scenario(cenario =>
        {
            cenario.Get.Url("/teste/autenticado");
            cenario.WithBearerToken(TokenDeTeste.Gerar("usuario-1", []));
            cenario.StatusCodeShouldBe(200);
        });
        await EnviarAteChegaremOsTresSinaisAsync(host, envios);

        envios.Select(envio => envio.Caminho).Distinct().Order().ShouldBe(Sinais);
        envios.ShouldAllBe(envio => TemOServico(envio.Corpo));
    }

    // O span da requisição termina logo depois que a resposta chega ao teste; força o envio até ele ir junto.
    private static async Task EnviarAteChegaremOsTresSinaisAsync(IAlbaHost host, ConcurrentQueue<(string Caminho, byte[] Corpo)> envios)
    {
        var limite = TimeProvider.System.GetUtcNow().AddSeconds(10);
        while (!Sinais.All(sinal => envios.Any(envio => envio.Caminho == sinal)) && TimeProvider.System.GetUtcNow() < limite)
        {
            host.Services.GetRequiredService<TracerProvider>().ForceFlush();
            host.Services.GetRequiredService<MeterProvider>().ForceFlush();
            host.Services.GetRequiredService<LoggerProvider>().ForceFlush();
            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        }
    }

    // O nome do serviço vai como texto UTF-8 dentro do protobuf.
    private static bool TemOServico(byte[] corpo) => corpo.AsSpan().IndexOf("integrationhub-api"u8) >= 0;
}
