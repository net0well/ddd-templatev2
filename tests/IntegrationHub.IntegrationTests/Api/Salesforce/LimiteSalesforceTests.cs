using System.Globalization;
using System.Text.Json;
using Alba;
using static IntegrationHub.IntegrationTests.Api.Salesforce.ConsultasSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.Salesforce;

// O limite do appsettings.json: 30 requisições por minuto por usuário, somadas em todas as rotas do Salesforce.
public sealed class LimiteSalesforceTests(Infraestrutura infraestrutura)
{
    private const int Limite = 30;

    [Fact]
    public async Task DeveResponder429ComRetryAfterSemChamarOSalesforce_QuandoPassarDoLimite()
    {
        using var salesforce = new SalesforceFalso();
        ResponderComRegistros(salesforce);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var atendidas = new List<int>();
        for (var chamada = 0; chamada < Limite; chamada++)
            atendidas.Add((await ChamarAsync(host, Todas[chamada % Todas.Length].Url)).Context.Response.StatusCode);
        var chamadasAntes = salesforce.ChamadasApi().Count;
        var recusadas = new List<IScenarioResult>();
        foreach (var consulta in Todas)
            recusadas.Add(await ChamarAsync(host, consulta.Url));
        // O limite é por usuário: outro usuário continua sendo atendido.
        var deOutroUsuario = await ChamarAsync(host, Todas[0].Url, "outro-usuario");

        atendidas.ShouldAllBe(status => status == 200);
        atendidas.Count.ShouldBe(Limite);
        chamadasAntes.ShouldBe(Limite);
        foreach (var recusada in recusadas)
        {
            recusada.Context.Response.StatusCode.ShouldBe(429);
            (await recusada.ReadAsJsonAsync<JsonElement>()).GetProperty("codigo").GetString().ShouldBe("comum.limite_requisicoes");
            int.Parse(recusada.Context.Response.Headers.RetryAfter.ToString(), CultureInfo.InvariantCulture).ShouldBeGreaterThan(0);
        }

        deOutroUsuario.Context.Response.StatusCode.ShouldBe(200);
        salesforce.ChamadasApi().Count.ShouldBe(Limite + 1);
    }

    private static Task<IScenarioResult> ChamarAsync(IAlbaHost host, string url, string usuario = AutorId) =>
        host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            cenario.WithBearerToken(TokenAnalista(usuario));
            cenario.IgnoreStatusCode();
        });
}
