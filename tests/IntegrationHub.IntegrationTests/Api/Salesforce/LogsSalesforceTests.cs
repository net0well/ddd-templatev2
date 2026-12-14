using Alba;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using static IntegrationHub.IntegrationTests.Api.Salesforce.ConsultasSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.Salesforce;

// De Information para cima, nenhum dado pessoal: nem o filtro de quem consultou, nem os campos dos leads e dos casos, nem a
// mensagem que o Wolverine escreve quando a consulta falha.
public sealed class LogsSalesforceTests(Infraestrutura infraestrutura)
{
    private const string NomeFiltrado = "Lara Filtrada";

    [Fact]
    public async Task DeveNaoRegistrarDadoPessoalDeInformationParaCima_QuandoConsultarEAtualizar()
    {
        var coletor = new ColetorLogs();
        using var salesforce = new SalesforceFalso();
        ResponderComRegistros(salesforce);
        // A consulta com este nome falha (500): o Wolverine registra a mensagem que falhou.
        salesforce.ResponderConsulta("Lara Filtrada.*Falha", 400, Erro("INVALID_FIELD", "No such column on entity 'Lead'."), prioridade: 1);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, builder =>
        {
            salesforce.Configurar(builder);
            builder.ConfigureLogging(logging => logging.AddProvider(coletor));
        });

        await ChamarAsync(host, $"/api/v1/leads?nome={Uri.EscapeDataString(NomeFiltrado)}", 200);
        await ChamarAsync(host, $"/api/v1/leads/{IdLead}", 200);
        await ChamarAsync(host, $"/api/v1/casos/{IdCaso}", 200);
        await ChamarAsync(host, $"/api/v1/leads?nome={Uri.EscapeDataString($"{NomeFiltrado} Falha")}", 500);

        string[] proibidos =
        [
            NomeFiltrado, "Lara Teste", "Empresa Teste A", "lara.teste@example.com", "5555-0300", "Analista Teste", "Pedido de treinamento"
        ];
        coletor.Erros.ShouldContain(registro => registro.Contains("ListarLeadsRequest"));
        coletor.Registros.Where(registro => proibidos.Any(registro.Contains)).ShouldBeEmpty();
    }

    private static Task<IScenarioResult> ChamarAsync(IAlbaHost host, string url, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            cenario.WithBearerToken(TokenAnalista());
            cenario.StatusCodeShouldBe(status);
        });
}
