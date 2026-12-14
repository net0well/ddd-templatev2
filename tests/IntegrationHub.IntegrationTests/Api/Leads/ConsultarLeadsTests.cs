using System.Text.Json;
using Alba;
using IntegrationHub.IntegrationTests.Api.Salesforce;
using static IntegrationHub.IntegrationTests.Api.Salesforce.ConsultasSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.Leads;

public sealed class ConsultarLeadsTests(Infraestrutura infraestrutura)
{
    private const string MensagemIdCrm = "Informe um ID do Salesforce com 18 caracteres.";
    private const string IdDeConta = "001gL00002IDMCDQA5";

    [Fact]
    public async Task DeveListarOsLeadsComOsOitoCampos_QuandoUmAnalistaChamar()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Lead", 200, Registros(LeadLara, LeadNina));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await ChamarAsync(host, "/api/v1/leads", 200);

        var pagina = await resultado.ReadAsJsonAsync<JsonElement>();
        var itens = pagina.GetProperty("itens").EnumerateArray().ToList();
        itens.Select(item => item.EnumerateObject().Select(campo => campo.Name).ToList()).ShouldAllBe(campos =>
            campos.SequenceEqual(new[] { "idCrm", "nome", "empresa", "email", "telefone", "status", "origem", "criadoEm" }));
        itens.Select(Resumo).ShouldBe(
        [
            "00QgL00000m8lSjUAI|Lara Teste|Empresa Teste A|lara.teste@example.com|+55 11 5555-0300|Open - Not Contacted|Web|2026-12-09T16:21:33+00:00",
            "00QgL00000m8lSlUAI|Nina Ficticia|Empresa Teste C|nina.ficticia@example.com|+55 11 5555-0320|Open - Not Contacted|Partner Referral|2026-12-09T16:21:33+00:00",
        ]);
        pagina.GetProperty("pagina").GetInt32().ShouldBe(1);
        pagina.GetProperty("tamanhoPagina").GetInt32().ShouldBe(20);
        pagina.GetProperty("temProximaPagina").GetBoolean().ShouldBeFalse();
        salesforce.Consultas().ShouldHaveSingleItem().ShouldStartWith("SELECT Id, Name, Company, Email, Phone, Status, LeadSource, CreatedDate FROM Lead");
    }

    [Fact]
    public async Task DevePedirAPagina1ComVinteItens_QuandoNaoInformarAPagina()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Lead", 200, Registros());
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        await ChamarAsync(host, "/api/v1/leads", 200);

        salesforce.Consultas().ShouldHaveSingleItem().ShouldEndWith(" LIMIT 21 OFFSET 0");
    }

    [Fact]
    public async Task DevePedirOTamanhoMaisUmAPartirDoDeslocamento_QuandoPedirUmaPagina()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Lead", 200, Registros(LeadLara));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await ChamarAsync(host, "/api/v1/leads?pagina=3&tamanhoPagina=10", 200);

        salesforce.Consultas().ShouldHaveSingleItem().ShouldEndWith(" LIMIT 11 OFFSET 20");
        var pagina = await resultado.ReadAsJsonAsync<JsonElement>();
        pagina.GetProperty("pagina").GetInt32().ShouldBe(3);
        pagina.GetProperty("tamanhoPagina").GetInt32().ShouldBe(10);
    }

    // Deslocamento de exatamente 2.000 registros: (101 - 1) x 20.
    [Fact]
    public async Task DeveConsultarOSalesforce_QuandoODeslocamentoForExatamente2000()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Lead", 200, Registros());
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        await ChamarAsync(host, "/api/v1/leads?pagina=101&tamanhoPagina=20", 200);

        salesforce.Consultas().ShouldHaveSingleItem().ShouldEndWith(" LIMIT 21 OFFSET 2000");
    }

    [Fact]
    public async Task DeveResponder400SemChamarOSalesforce_QuandoAPaginaOuOTamanhoForemInvalidos()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var campos = new List<string>
        {
            await CampoRecusadoAsync(host, "/api/v1/leads?pagina=0"),
            await CampoRecusadoAsync(host, "/api/v1/leads?tamanhoPagina=0"),
            await CampoRecusadoAsync(host, "/api/v1/leads?tamanhoPagina=101"),
        };

        campos.ShouldBe(["pagina", "tamanhoPagina", "tamanhoPagina"]);
        salesforce.Chamadas().ShouldBeEmpty();
    }

    // Deslocamento de 2.020 registros: (102 - 1) x 20.
    [Fact]
    public async Task DeveResponder400NoCampoPagina_QuandoPassarDos2000PrimeirosRegistros()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await ChamarAsync(host, "/api/v1/leads?pagina=102&tamanhoPagina=20", 400);

        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("comum.validacao");
        Mensagens(problema, "pagina").ShouldBe(["Use filtros para ir além dos 2.000 primeiros registros."]);
        salesforce.Chamadas().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder400SemChamarOSalesforce_QuandoUmFiltroPassarDe80Caracteres()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var campos = new List<string>
        {
            await CampoRecusadoAsync(host, $"/api/v1/leads?nome={new string('a', 81)}"),
            await CampoRecusadoAsync(host, $"/api/v1/leads?status={new string('b', 81)}"),
        };

        campos.ShouldBe(["nome", "status"]);
        salesforce.Chamadas().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponderOLead_QuandoOIdCrmExistir()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta($" FROM Lead WHERE Id = '{IdLead}'", 200, Registros(LeadLara));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await ChamarAsync(host, $"/api/v1/leads/{IdLead}", 200);

        Resumo(await resultado.ReadAsJsonAsync<JsonElement>()).ShouldBe(
            "00QgL00000m8lSjUAI|Lara Teste|Empresa Teste A|lara.teste@example.com|+55 11 5555-0300|Open - Not Contacted|Web|2026-12-09T16:21:33+00:00");
        salesforce.ChamadasApi().ShouldHaveSingleItem();
    }

    // O Salesforce devolve zero registros para um id que não existe e para o id de outro objeto.
    [Fact]
    public async Task DeveResponder404ComOCodigo_QuandoOLeadNaoExistirOuForDeOutroObjeto()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Lead", 200, Registros());
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var naoExiste = await ChamarAsync(host, "/api/v1/leads/00QgL00000ZZZZZZZZ", 404);
        var deConta = await ChamarAsync(host, $"/api/v1/leads/{IdDeConta}", 404);

        foreach (var resultado in new[] { naoExiste, deConta })
        {
            var problema = await resultado.ReadAsJsonAsync<JsonElement>();
            problema.GetProperty("codigo").GetString().ShouldBe("leads.lead_nao_encontrado");
            problema.GetProperty("detail").GetString().ShouldBe("Lead não encontrado no Salesforce.");
        }
    }

    [Fact]
    public async Task DeveResponder400NoCampoIdCrmSemChamarOSalesforce_QuandoOIdCrmNaoTiver18LetrasOuDigitos()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var mensagens = new List<string[]>();
        foreach (var idCrm in new[] { "00QgL00000m8lSjUA", "00QgL00000m8lSjUAIX", "00QgL00000m8lSjUA-" })
        {
            var resultado = await ChamarAsync(host, $"/api/v1/leads/{idCrm}", 400);
            var problema = await resultado.ReadAsJsonAsync<JsonElement>();
            problema.GetProperty("codigo").GetString().ShouldBe("comum.validacao");
            mensagens.Add(Mensagens(problema, "idCrm"));
        }

        mensagens.ShouldBe([[MensagemIdCrm], [MensagemIdCrm], [MensagemIdCrm]]);
        salesforce.Chamadas().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder400SemChamarOSalesforce_QuandoOIdCrmTiverOs15CaracteresDaFormaCurta()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await ChamarAsync(host, "/api/v1/leads/00QgL00000m8lSj", 400);

        Mensagens(await resultado.ReadAsJsonAsync<JsonElement>(), "idCrm").ShouldBe([MensagemIdCrm]);
        salesforce.Chamadas().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponderComNoStore_QuandoListarEObterLeads()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Lead", 200, Registros(LeadLara));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var lista = await ChamarAsync(host, "/api/v1/leads", 200);
        var detalhe = await ChamarAsync(host, $"/api/v1/leads/{IdLead}", 200);

        foreach (var resultado in new[] { lista, detalhe })
        {
            resultado.Context.Response.Headers.CacheControl.ToString().ShouldBe("no-store,no-cache");
            resultado.Context.Response.Headers.Pragma.ToString().ShouldBe("no-cache");
        }
    }

    // As aspas, a barra, o por cento e o sublinhado viram texto no LIKE: o Salesforce recebe cada um escapado.
    [Fact]
    public async Task DeveResponder200ComOSoqlEscapado_QuandoONomeTiverAspasBarraPorcentoESublinhado()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Lead", 200, Registros());
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        await ChamarAsync(host, $"/api/v1/leads?nome={Uri.EscapeDataString(@"O'Br\ie%n_")}", 200);

        salesforce.Consultas().ShouldHaveSingleItem().ShouldContain(@" WHERE Name LIKE 'O\'Br\\ie\%n\_%' ORDER BY Name, Id");
    }

    [Fact]
    public async Task DeveIgnorarOFiltro_QuandoONomeOuOStatusVieremVaziosOuSoComEspacos()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Lead", 200, Registros());
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        await ChamarAsync(host, "/api/v1/leads?nome=&status=%20%20%20", 200);

        salesforce.Consultas().ShouldHaveSingleItem().ShouldBe(
            "SELECT Id, Name, Company, Email, Phone, Status, LeadSource, CreatedDate FROM Lead ORDER BY Name, Id LIMIT 21 OFFSET 0");
    }

    [Fact]
    public async Task DeveMandarNulo_QuandoUmCampoEstiverVazioNoSalesforce()
    {
        using var salesforce = new SalesforceFalso();
        var semEmail = Lead(IdLead, "Lara Teste", "Empresa Teste A", null, "+55 11 5555-0300", "Open - Not Contacted", "Web",
            "2026-12-09T16:21:33.000+0000");
        salesforce.ResponderConsulta(" FROM Lead", 200, Registros(semEmail));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await ChamarAsync(host, $"/api/v1/leads/{IdLead}", 200);

        var lead = await resultado.ReadAsJsonAsync<JsonElement>();
        lead.TryGetProperty("email", out var email).ShouldBeTrue();
        email.ValueKind.ShouldBe(JsonValueKind.Null);
        lead.GetProperty("telefone").GetString().ShouldBe("+55 11 5555-0300");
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

    private static string Resumo(JsonElement lead) =>
        $"{lead.GetProperty("idCrm").GetString()}|{lead.GetProperty("nome").GetString()}|{lead.GetProperty("empresa").GetString()}|" +
        $"{lead.GetProperty("email").GetString()}|{lead.GetProperty("telefone").GetString()}|{lead.GetProperty("status").GetString()}|" +
        $"{lead.GetProperty("origem").GetString()}|{lead.GetProperty("criadoEm").GetString()}";
}
