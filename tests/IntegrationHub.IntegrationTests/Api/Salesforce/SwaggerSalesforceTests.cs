using System.Text.Json;
using Alba;

namespace IntegrationHub.IntegrationTests.Api.Salesforce;

public sealed class SwaggerSalesforceTests(Infraestrutura infraestrutura)
{
    private static readonly string[] Assuntos = ["leads", "casos", "produtos", "contas", "contatos", "oportunidades"];

    // Cada rota do Salesforce no documento: o caminho, o método, o grupo e a resposta de sucesso.
    private static readonly (string Caminho, string Metodo, string Grupo, string Sucesso)[] Rotas =
    [
        ("/api/v1/leads", "get", "Leads", "200"),
        ("/api/v1/leads/{idCrm}", "get", "Leads", "200"),
        ("/api/v1/casos", "get", "Casos", "200"),
        ("/api/v1/casos/{idCrm}", "get", "Casos", "200"),
        ("/api/v1/produtos", "get", "Produtos", "200"),
        ("/api/v1/produtos/{idCrm}", "get", "Produtos", "200"),
        ("/api/v1/produtos/{idCrm}/precos", "get", "Produtos", "200"),
        ("/api/v1/contas/{idCrm}", "patch", "Contas", "204"),
        ("/api/v1/contatos/{idCrm}", "patch", "Contatos", "204"),
        ("/api/v1/oportunidades/{idCrm}", "patch", "Oportunidades", "204"),
    ];

    [Fact]
    public async Task DeveMostrarAsDezRotasNosSeisGruposComResumoERespostas_QuandoLerODocumento()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await host.Scenario(cenario =>
        {
            cenario.Get.Url("/swagger/v1/swagger.json");
            cenario.StatusCodeShouldBe(200);
        });

        var caminhos = JsonDocument.Parse(await resultado.ReadAsTextAsync()).RootElement.GetProperty("paths");
        var doSalesforce = caminhos.EnumerateObject()
            .Where(caminho => Assuntos.Any(assunto => caminho.Name.StartsWith($"/api/v1/{assunto}", StringComparison.Ordinal)))
            .SelectMany(caminho => caminho.Value.EnumerateObject().Select(operacao => $"{operacao.Name} {caminho.Name}"))
            .ToList();
        var descricoes = new List<string>();
        foreach (var (caminho, metodo, grupo, sucesso) in Rotas)
        {
            var operacao = caminhos.GetProperty(caminho).GetProperty(metodo);
            var respostas = operacao.GetProperty("responses").EnumerateObject().Select(resposta => resposta.Name).ToList();
            // O 422 da recusa do CRM só vale nos PATCH; os outros erros comuns vêm da base dos controllers.
            string[] esperadas = metodo == "patch"
                ? [sucesso, "400", "401", "403", "404", "422", "429", "503"]
                : [sucesso, "400", "401", "403", "404", "429", "503"];
            descricoes.Add($"{metodo} {caminho}: " +
                $"{operacao.GetProperty("tags").EnumerateArray().ShouldHaveSingleItem().GetString()}|" +
                $"{operacao.GetProperty("summary").GetString()!.Contains("direto do Salesforce", StringComparison.Ordinal)}|" +
                $"{esperadas.All(respostas.Contains)}");
        }

        doSalesforce.ShouldBe(Rotas.Select(rota => $"{rota.Metodo} {rota.Caminho}"), ignoreOrder: true);
        descricoes.ShouldBe(Rotas.Select(rota => $"{rota.Metodo} {rota.Caminho}: {rota.Grupo}|True|True"));
        salesforce.Chamadas().ShouldBeEmpty();
    }
}
