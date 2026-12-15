using System.Text.Json;
using Alba;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using static IntegrationHub.IntegrationTests.Api.Salesforce.ConsultasSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.Salesforce;

// De Information para cima, nenhum dado pessoal: nem o filtro de quem consultou, nem os campos dos leads e dos casos, nem o
// valor enviado no PATCH ou a recusa do Salesforce que o repete, nem a mensagem que o Wolverine escreve quando a consulta ou a
// atualização falha. E o texto da rota ou da query nunca abre linha nova no log.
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

    // Um CR e um LF no idCrm da rota ou num filtro não abrem linha nova no log: a linha que o Wolverine escreve quando a
    // validação falha traz os dois escritos como texto.
    [Fact]
    public async Task DeveEscreverAQuebraComoTextoNumaLinhaSo_QuandoOIdCrmOuUmFiltroComCrLfFalharNaValidacao()
    {
        var coletor = new ColetorLogs();
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, builder =>
        {
            salesforce.Configurar(builder);
            builder.ConfigureLogging(logging => logging.AddProvider(coletor));
        });
        // O {0} recebe o valor com a quebra; a página 0 faz a validação falhar quando o filtro em si é válido.
        (string Request, string Marca, string Url)[] consultas =
        [
            ("ObterLeadRequest", "LEAD", "/api/v1/leads/{0}"),
            ("ObterCasoRequest", "CASO", "/api/v1/casos/{0}"),
            ("ObterProdutoRequest", "PRODUTO", "/api/v1/produtos/{0}"),
            ("ListarPrecosProdutoRequest", "PRECOS", "/api/v1/produtos/{0}/precos"),
            ("ListarCasosRequest", "CONTA-CASOS", "/api/v1/casos?contaIdCrm={0}"),
            ("ListarCasosRequest", "STATUS-CASOS", "/api/v1/casos?status={0}&pagina=0"),
            ("ListarProdutosRequest", "NOME-PRODUTOS", "/api/v1/produtos?nome={0}&pagina=0"),
            ("ListarLeadsRequest", "STATUS-LEADS", "/api/v1/leads?status={0}&pagina=0"),
        ];
        var atualizacoes = AtualizacoesSalesforceTeste.Todas
            .Select(atualizacao => (Request: $"Atualizar{atualizacao.Objeto}Request", Marca: atualizacao.Objeto.ToUpperInvariant(),
                Atualizacao: atualizacao))
            .ToList();
        var respostas = new List<string>();

        foreach (var (_, marca, url) in consultas)
            respostas.Add(await CodigoAsync(host,
                cenario => cenario.Get.Url(url.Replace("{0}", Forjado(marca), StringComparison.Ordinal)), TokenAnalista()));
        foreach (var (_, marca, atualizacao) in atualizacoes)
            respostas.Add(await CodigoAsync(host, cenario =>
            {
                var url = atualizacao.Url.Replace(atualizacao.IdCrm, Forjado(marca), StringComparison.Ordinal);
                cenario.Post.Json(atualizacao.Corpo).ToUrl(url);
                cenario.ConfigureHttpContext(contexto => contexto.Request.Method = "PATCH");
            }, AtualizacoesSalesforceTeste.TokenAdmin()));

        respostas.ShouldBe(Enumerable.Repeat("400 comum.validacao", consultas.Length + atualizacoes.Count));
        salesforce.ChamadasApi().ShouldBeEmpty();
        coletor.Registros.Where(registro => registro.Contains("\rfail: LINHA-FORJADA") || registro.Contains("\nfail: LINHA-FORJADA"))
            .ShouldBeEmpty();
        foreach (var (request, marca) in consultas.Select(consulta => (consulta.Request, consulta.Marca))
            .Concat(atualizacoes.Select(atualizacao => (atualizacao.Request, atualizacao.Marca))))
            coletor.Erros.ShouldContain(
                registro => registro.Contains($"{request} {{") && registro.Contains($@"x\r\nfail: LINHA-FORJADA-{marca}"),
                $"{request} com LINHA-FORJADA-{marca}");
    }

    // O valor com CR e LF no meio, que o controller não apara, já codificado para a url.
    private static string Forjado(string marca) => Uri.EscapeDataString($"x\r\nfail: LINHA-FORJADA-{marca}");

    private static async Task<string> CodigoAsync(IAlbaHost host, Action<Scenario> montar, string token)
    {
        var resultado = await host.Scenario(cenario =>
        {
            montar(cenario);
            cenario.WithBearerToken(token);
            cenario.IgnoreStatusCode();
        });

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        return $"{resultado.Context.Response.StatusCode} {problema.GetProperty("codigo").GetString()}";
    }

    private static Task<IScenarioResult> ChamarAsync(IAlbaHost host, string url, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            cenario.WithBearerToken(TokenAnalista());
            cenario.StatusCodeShouldBe(status);
        });
}
