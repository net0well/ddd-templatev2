using System.Text.Json;
using Alba;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using static IntegrationHub.IntegrationTests.Api.Salesforce.ConsultasSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.Salesforce;

// O que o hub não espera do Salesforce vira 500 com um Error no log, sem o corpo da resposta, o SOQL nem o segredo.
public sealed class FalhasSalesforceTests(Infraestrutura infraestrutura)
{
    private const string SegredoDoSalesforce = "segredo-do-salesforce-que-nao-pode-ir-para-o-log";

    [Fact]
    public async Task DeveResponder500ERegistrarErroSemOCorpo_QuandoOSalesforceRecusarOTokenRenovado()
    {
        const string MensagemDoSalesforce = "Session expired or invalid for this test";
        using var salesforce = new SalesforceFalso();
        ResponderATodas(salesforce, 401, Erro("INVALID_SESSION_ID", MensagemDoSalesforce));
        var coletor = new ColetorLogs();
        await using var host = await IniciarAsync(salesforce, coletor);

        var problema = await ChamarAsync(host, "/api/v1/leads", 500);

        problema.GetProperty("codigo").GetString().ShouldBe("comum.erro_interno");
        // O 401 renova o token e repete a consulta uma vez: duas consultas e dois pedidos de token.
        salesforce.Consultas().Count.ShouldBe(2);
        salesforce.Chamadas().Count(chamada => chamada.Path == SalesforceFalso.CaminhoDoToken).ShouldBe(2);
        coletor.Erros.ShouldNotBeEmpty();
        coletor.Registros.Where(registro => registro.Contains(MensagemDoSalesforce)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    public async Task DeveResponder500SemOSegredoNemOCorpo_QuandoOSalesforceRecusarACredencial(int status)
    {
        const string MensagemDoSalesforce = "authentication failure for this test";
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderAoToken(status, new { error = "invalid_client", error_description = MensagemDoSalesforce });
        var coletor = new ColetorLogs();
        await using var host = await IniciarAsync(salesforce, coletor);

        var problema = await ChamarAsync(host, "/api/v1/leads", 500);

        problema.GetProperty("codigo").GetString().ShouldBe("comum.erro_interno");
        salesforce.ChamadasApi().ShouldBeEmpty();
        coletor.Erros.ShouldNotBeEmpty();
        coletor.Registros.Where(registro => registro.Contains(SegredoDoSalesforce) || registro.Contains(MensagemDoSalesforce)).ShouldBeEmpty();
        JsonSerializer.Serialize(problema).ShouldNotContain(MensagemDoSalesforce);
    }

    // A mensagem do 400 do Salesforce repete o SOQL, que leva o filtro de quem chamou.
    [Theory]
    [InlineData(400, "INVALID_FIELD")]
    [InlineData(403, "INSUFFICIENT_ACCESS")]
    public async Task DeveResponder500SemSoqlNemCorpo_QuandoOSalesforceRecusarAConsulta(int status, string codigo)
    {
        const string MensagemDoSalesforce = "SELECT Id, Name FROM Lead WHERE Name LIKE 'Filtro%' ERROR at Row:1:Column:8";
        using var salesforce = new SalesforceFalso();
        ResponderATodas(salesforce, status, Erro(codigo, MensagemDoSalesforce));
        var coletor = new ColetorLogs();
        await using var host = await IniciarAsync(salesforce, coletor);

        var problema = await ChamarAsync(host, "/api/v1/leads?nome=FiltroDoTeste", 500);

        problema.GetProperty("codigo").GetString().ShouldBe("comum.erro_interno");
        salesforce.Consultas().ShouldHaveSingleItem();
        coletor.Erros.ShouldNotBeEmpty();
        coletor.Registros.Where(registro =>
                registro.Contains("FROM Lead") || registro.Contains("FiltroDoTeste") || registro.Contains("ERROR at Row"))
            .ShouldBeEmpty();
        JsonSerializer.Serialize(problema).ShouldNotContain("FROM Lead");
    }

    private Task<IAlbaHost> IniciarAsync(SalesforceFalso salesforce, ColetorLogs coletor) =>
        AppTeste.IniciarAsync(infraestrutura, builder =>
        {
            salesforce.Configurar(builder);
            builder.UseSetting("Conectores:Salesforce:ClientSecret", SegredoDoSalesforce);
            builder.ConfigureLogging(logging => logging.AddProvider(coletor));
        });

    private static async Task<JsonElement> ChamarAsync(IAlbaHost host, string url, int status)
    {
        var resultado = await host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            cenario.WithBearerToken(TokenAnalista());
            cenario.StatusCodeShouldBe(status);
        });

        return await resultado.ReadAsJsonAsync<JsonElement>();
    }
}
