using Alba;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using static IntegrationHub.IntegrationTests.Api.Salesforce.ConsultasSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.Salesforce;

// De Information para cima, nenhum dado pessoal: nem o filtro de quem consultou, nem os campos dos leads e dos casos, nem o
// valor enviado no PATCH ou a recusa do Salesforce que o repete, nem a mensagem que o Wolverine escreve quando a consulta ou a
// atualização falha.
public sealed class LogsSalesforceTests(Infraestrutura infraestrutura)
{
    private const string NomeFiltrado = "Lara Filtrada";
    private const string EmailRecusado = "contato.recusado@example.com";

    [Fact]
    public async Task DeveNaoRegistrarDadoPessoalDeInformationParaCima_QuandoConsultarEAtualizar()
    {
        var coletor = new ColetorLogs();
        using var salesforce = new SalesforceFalso();
        ResponderComRegistros(salesforce);
        // A consulta com este nome falha (500): o Wolverine registra a mensagem que falhou.
        salesforce.ResponderConsulta("Lara Filtrada.*Falha", 400, Erro("INVALID_FIELD", "No such column on entity 'Lead'."), prioridade: 1);
        // A recusa do e-mail repete o valor enviado, como na org de dev.
        salesforce.Responder("PATCH", $"sobjects/Contact/{AtualizacoesSalesforceTeste.IdContato}", 400,
            Erro("INVALID_EMAIL_ADDRESS", $"Email: invalid email address: {EmailRecusado}"));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, builder =>
        {
            salesforce.Configurar(builder);
            builder.ConfigureLogging(logging => logging.AddProvider(coletor));
        });

        await ChamarAsync(host, $"/api/v1/leads?nome={Uri.EscapeDataString(NomeFiltrado)}", 200);
        await ChamarAsync(host, $"/api/v1/leads/{IdLead}", 200);
        await ChamarAsync(host, $"/api/v1/casos/{IdCaso}", 200);
        await ChamarAsync(host, $"/api/v1/leads?nome={Uri.EscapeDataString($"{NomeFiltrado} Falha")}", 500);
        await host.Scenario(cenario =>
        {
            cenario.Post.Json(new { email = EmailRecusado, cargo = "Cargo Recusado" }).ToUrl($"/api/v1/contatos/{AtualizacoesSalesforceTeste.IdContato}");
            cenario.ConfigureHttpContext(contexto => contexto.Request.Method = "PATCH");
            cenario.WithBearerToken(AtualizacoesSalesforceTeste.TokenAdmin());
            cenario.StatusCodeShouldBe(422);
        });

        string[] proibidos =
        [
            NomeFiltrado, "Lara Teste", "Empresa Teste A", "lara.teste@example.com", "5555-0300", "Analista Teste", "Pedido de treinamento",
            EmailRecusado, "invalid email address", "Cargo Recusado", AtualizacoesSalesforceTeste.AutorNome
        ];
        coletor.Erros.ShouldContain(registro => registro.Contains("ListarLeadsRequest"));
        coletor.Erros.ShouldContain(registro => registro.Contains("AtualizarContatoRequest"));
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
