using System.Text.Json;
using Alba;
using IntegrationHub.IntegrationTests.Api.Salesforce;
using static IntegrationHub.IntegrationTests.Api.Salesforce.ConsultasSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.Casos;

public sealed class ConsultarCasosTests(Infraestrutura infraestrutura)
{
    private const string MensagemIdCrm = "Informe um ID do Salesforce com 18 caracteres.";
    private const string ContaIdCrm = "001gL00002ICAD8QAP";
    private const string IdContato = "003gL00000Lw5S3QAJ";

    private static readonly object CasoFechado = Caso("500gL00001naJnRQAU", "00001030", "Caso Teste 05 - Atualização de cadastro", "Closed",
        "Medium", "Web", ContaIdCrm, "2026-12-14T17:43:58.000+0000", "2026-12-14T17:43:58.000+0000");

    [Fact]
    public async Task DeveListarOsCasosComOsNoveCampos_QuandoUmAnalistaChamar()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Case", 200, Registros(CasoTreinamento, CasoFechado));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await ChamarAsync(host, "/api/v1/casos", 200);

        var pagina = await resultado.ReadAsJsonAsync<JsonElement>();
        var itens = pagina.GetProperty("itens").EnumerateArray().ToList();
        itens.Select(item => item.EnumerateObject().Select(campo => campo.Name).ToList()).ShouldAllBe(campos => campos.SequenceEqual(
            new[] { "idCrm", "numero", "assunto", "status", "prioridade", "origem", "contaIdCrm", "criadoEm", "fechadoEm" }));
        itens.Select(Resumo).ShouldBe(
        [
            "500gL00001naJnSQAU|00001031|Caso Teste 06 - Pedido de treinamento|Escalated|Low|Phone|001gL00002ICAD9QAP|2026-12-14T17:43:58+00:00|",
            "500gL00001naJnRQAU|00001030|Caso Teste 05 - Atualização de cadastro|Closed|Medium|Web|001gL00002ICAD8QAP|2026-12-14T17:43:58+00:00|2026-12-14T17:43:58+00:00",
        ]);
        pagina.GetProperty("temProximaPagina").GetBoolean().ShouldBeFalse();
        salesforce.Consultas().ShouldHaveSingleItem().ShouldStartWith(
            "SELECT Id, CaseNumber, Subject, Status, Priority, Origin, AccountId, CreatedDate, ClosedDate FROM Case");
    }

    [Fact]
    public async Task DeveResponder400NoCampoContaIdCrmSemChamarOSalesforce_QuandoAContaForInvalida()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await ChamarAsync(host, "/api/v1/casos?contaIdCrm=001gL00002ICAD8", 400);

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("comum.validacao");
        Mensagens(problema, "contaIdCrm").ShouldBe([MensagemIdCrm]);
        salesforce.Chamadas().ShouldBeEmpty();
    }

    // Página 1 com 20 itens por padrão; o caso a mais só marca a próxima página.
    [Fact]
    public async Task DeveAplicarAsRegrasDaPaginaEDoStatus_QuandoListarCasos()
    {
        using var salesforce = new SalesforceFalso();
        var vinteEUm = Enumerable.Range(1, 21)
            .Select(numero => Caso($"500gL00001naJ{numero:D3}AA", $"{numero:D8}", $"Caso Teste {numero}", "New", "Low", "Web", ContaIdCrm,
                "2026-12-14T17:43:58.000+0000", null))
            .ToArray();
        salesforce.ResponderConsulta(" FROM Case", 200, Registros(vinteEUm));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var padrao = await (await ChamarAsync(host, "/api/v1/casos", 200)).ReadAsJsonAsync<JsonElement>();
        var campos = new List<string>
        {
            await CampoRecusadoAsync(host, "/api/v1/casos?pagina=0"),
            await CampoRecusadoAsync(host, "/api/v1/casos?tamanhoPagina=101"),
            await CampoRecusadoAsync(host, "/api/v1/casos?pagina=102&tamanhoPagina=20"),
            await CampoRecusadoAsync(host, $"/api/v1/casos?status={new string('s', 81)}"),
        };

        salesforce.Consultas().ShouldHaveSingleItem().ShouldEndWith(" ORDER BY CreatedDate DESC, Id DESC LIMIT 21 OFFSET 0");
        padrao.GetProperty("itens").GetArrayLength().ShouldBe(20);
        padrao.GetProperty("pagina").GetInt32().ShouldBe(1);
        padrao.GetProperty("tamanhoPagina").GetInt32().ShouldBe(20);
        padrao.GetProperty("temProximaPagina").GetBoolean().ShouldBeTrue();
        campos.ShouldBe(["pagina", "tamanhoPagina", "pagina", "status"]);
    }

    [Fact]
    public async Task DeveResponderOCaso_QuandoOIdCrmExistir()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta($" FROM Case WHERE Id = '{IdCaso}'", 200, Registros(CasoTreinamento));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await ChamarAsync(host, $"/api/v1/casos/{IdCaso}", 200);

        Resumo(await resultado.ReadAsJsonAsync<JsonElement>()).ShouldBe(
            "500gL00001naJnSQAU|00001031|Caso Teste 06 - Pedido de treinamento|Escalated|Low|Phone|001gL00002ICAD9QAP|2026-12-14T17:43:58+00:00|");
        salesforce.ChamadasApi().ShouldHaveSingleItem();
    }

    // O Salesforce devolve zero registros para um id que não existe e para o id de outro objeto.
    [Fact]
    public async Task DeveResponder404ComOCodigo_QuandoOCasoNaoExistirOuForDeOutroObjeto()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Case", 200, Registros());
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var naoExiste = await ChamarAsync(host, "/api/v1/casos/500gL00001ZZZZZZZZ", 404);
        var deContato = await ChamarAsync(host, $"/api/v1/casos/{IdContato}", 404);

        foreach (var resultado in new[] { naoExiste, deContato })
        {
            var problema = await resultado.ReadAsJsonAsync<JsonElement>();
            problema.GetProperty("codigo").GetString().ShouldBe("casos.caso_nao_encontrado");
            problema.GetProperty("detail").GetString().ShouldBe("Caso não encontrado no Salesforce.");
        }
    }

    [Fact]
    public async Task DeveResponder400SemChamarOSalesforce_QuandoOIdCrmDoCasoForInvalido()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var mensagens = new List<string[]>();
        foreach (var idCrm in new[] { "500gL00001naJnS", "500gL00001naJnSQA", "500gL00001naJnSQAUX", "500gL00001naJnSQA'" })
        {
            var resultado = await ChamarAsync(host, $"/api/v1/casos/{Uri.EscapeDataString(idCrm)}", 400);
            mensagens.Add(Mensagens(await resultado.ReadAsJsonAsync<JsonElement>(), "idCrm"));
        }

        mensagens.ShouldBe([[MensagemIdCrm], [MensagemIdCrm], [MensagemIdCrm], [MensagemIdCrm]]);
        salesforce.Chamadas().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponderComNoStore_QuandoListarEObterCasos()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Case", 200, Registros(CasoTreinamento));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var lista = await ChamarAsync(host, "/api/v1/casos", 200);
        var detalhe = await ChamarAsync(host, $"/api/v1/casos/{IdCaso}", 200);

        foreach (var resultado in new[] { lista, detalhe })
        {
            resultado.Context.Response.Headers.CacheControl.ToString().ShouldBe("no-store,no-cache");
            resultado.Context.Response.Headers.Pragma.ToString().ShouldBe("no-cache");
        }
    }

    // O id de um contato e o de uma conta sem casos: o Salesforce devolve zero registros, e a lista sai vazia.
    [Fact]
    public async Task DeveResponderListaVazia_QuandoAContaForDeOutroObjetoOuNaoTiverCasos()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Case", 200, Registros());
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var deContato = await (await ChamarAsync(host, $"/api/v1/casos?contaIdCrm={IdContato}", 200)).ReadAsJsonAsync<JsonElement>();
        var semCasos = await (await ChamarAsync(host, $"/api/v1/casos?contaIdCrm={ContaIdCrm}", 200)).ReadAsJsonAsync<JsonElement>();

        foreach (var pagina in new[] { deContato, semCasos })
        {
            pagina.GetProperty("itens").GetArrayLength().ShouldBe(0);
            pagina.GetProperty("temProximaPagina").GetBoolean().ShouldBeFalse();
        }

        salesforce.Consultas().Select(soql => soql.Contains($" WHERE AccountId = '{IdContato}' ")).ShouldBe([true, false]);
        salesforce.Consultas()[1].ShouldContain($" WHERE AccountId = '{ContaIdCrm}' ");
    }

    [Fact]
    public async Task DeveMandarAsDatasEmUtcComOffset_QuandoOSalesforceUsarOFormatoMaisZeroZeroZeroZero()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Case", 200, Registros(CasoFechado));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var lista = await (await ChamarAsync(host, "/api/v1/casos", 200)).ReadAsJsonAsync<JsonElement>();
        var detalhe = await (await ChamarAsync(host, "/api/v1/casos/500gL00001naJnRQAU", 200)).ReadAsJsonAsync<JsonElement>();

        foreach (var caso in new[] { lista.GetProperty("itens")[0], detalhe })
        {
            caso.GetProperty("criadoEm").GetString().ShouldBe("2026-12-14T17:43:58+00:00");
            caso.GetProperty("fechadoEm").GetString().ShouldBe("2026-12-14T17:43:58+00:00");
        }
    }

    private static Task<IScenarioResult> ChamarAsync(IAlbaHost host, string url, int status) =>
        host.Scenario(cenario =>
        {
            cenario.Get.Url(url);
            cenario.WithBearerToken(TokenAnalista());
            cenario.StatusCodeShouldBe(status);
        });

    // O único campo do 400, com uma mensagem só.
    private static async Task<string> CampoRecusadoAsync(IAlbaHost host, string url)
    {
        var problema = await (await ChamarAsync(host, url, 400)).ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("comum.validacao");
        var campo = problema.GetProperty("errors").EnumerateObject().ShouldHaveSingleItem();
        campo.Value.EnumerateArray().ShouldHaveSingleItem().GetString().ShouldNotBeNullOrWhiteSpace();

        return campo.Name;
    }

    private static string[] Mensagens(JsonElement problema, string campo) =>
        problema.GetProperty("errors").GetProperty(campo).EnumerateArray().Select(mensagem => mensagem.GetString()!).ToArray();

    private static string Resumo(JsonElement caso) =>
        $"{caso.GetProperty("idCrm").GetString()}|{caso.GetProperty("numero").GetString()}|{caso.GetProperty("assunto").GetString()}|" +
        $"{caso.GetProperty("status").GetString()}|{caso.GetProperty("prioridade").GetString()}|{caso.GetProperty("origem").GetString()}|" +
        $"{caso.GetProperty("contaIdCrm").GetString()}|{caso.GetProperty("criadoEm").GetString()}|{caso.GetProperty("fechadoEm").GetString()}";
}
