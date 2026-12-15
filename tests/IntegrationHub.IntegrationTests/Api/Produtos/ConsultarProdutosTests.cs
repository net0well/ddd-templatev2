using System.Globalization;
using System.Text.Json;
using Alba;
using IntegrationHub.IntegrationTests.Api.Salesforce;
using static IntegrationHub.IntegrationTests.Api.Salesforce.ConsultasSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.Produtos;

public sealed class ConsultarProdutosTests(Infraestrutura infraestrutura)
{
    private const string MensagemIdCrm = "Informe um ID do Salesforce com 18 caracteres.";
    private const string IdInativo = "01tgL00000WUBbYQAX";
    private const string IdDeConta = "001gL00002IDMCDQA5";

    private static readonly object ProdutoInativo = Produto(IdInativo, "Produto Teste 04", "PT-04", "Serviços", ativo: false);

    [Fact]
    public async Task DeveListarOsProdutosComOsCincoCampos_QuandoUmAnalistaChamar()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Product2", 200, Registros(ProdutoAtivo, ProdutoInativo));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await ChamarAsync(host, "/api/v1/produtos", 200);

        var pagina = await resultado.ReadAsJsonAsync<JsonElement>();
        var itens = pagina.GetProperty("itens").EnumerateArray().ToList();
        itens.Select(item => item.EnumerateObject().Select(campo => campo.Name).ToList())
            .ShouldAllBe(campos => campos.SequenceEqual(new[] { "idCrm", "nome", "codigo", "familia", "ativo" }));
        itens.Select(Resumo).ShouldBe(
        [
            "01tgL00000WUBbVQAX|Produto Teste 01|PT-01|Licenças|True",
            "01tgL00000WUBbYQAX|Produto Teste 04|PT-04|Serviços|False",
        ]);
        pagina.GetProperty("temProximaPagina").GetBoolean().ShouldBeFalse();
        salesforce.Consultas().ShouldHaveSingleItem().ShouldStartWith("SELECT Id, Name, ProductCode, Family, IsActive FROM Product2");
    }

    // O binding do bool aceita true e false em qualquer caixa e com espaços nas pontas; qualquer outro valor é recusado.
    [Fact]
    public async Task DeveAplicarOFiltroEmQualquerCaixaERecusarOutroValor_QuandoFiltrarPorAtivo()
    {
        const string select = "SELECT Id, Name, ProductCode, Family, IsActive FROM Product2";
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Product2", 200, Registros(ProdutoAtivo));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        await ChamarAsync(host, "/api/v1/produtos?ativo=TRUE", 200);
        await ChamarAsync(host, "/api/v1/produtos?ativo=False", 200);
        await ChamarAsync(host, "/api/v1/produtos?ativo=%20true%20", 200);
        var resultado = await ChamarAsync(host, "/api/v1/produtos?ativo=talvez", 400);

        salesforce.Consultas().ShouldBe(
        [
            $"{select} WHERE IsActive = true ORDER BY Name, Id LIMIT 21 OFFSET 0",
            $"{select} WHERE IsActive = false ORDER BY Name, Id LIMIT 21 OFFSET 0",
            $"{select} WHERE IsActive = true ORDER BY Name, Id LIMIT 21 OFFSET 0",
        ]);
        salesforce.ChamadasApi().Count.ShouldBe(3);
        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("comum.validacao");
        Mensagens(problema, "ativo").ShouldBe(["Valor ausente ou em formato inválido."]);
    }

    [Fact]
    public async Task DeveAplicarAsRegrasDaPaginaEDoNome_QuandoListarProdutos()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Product2", 200, Registros(ProdutoAtivo));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var padrao = await (await ChamarAsync(host, "/api/v1/produtos", 200)).ReadAsJsonAsync<JsonElement>();
        var campos = new List<string>
        {
            await CampoRecusadoAsync(host, "/api/v1/produtos?pagina=0"),
            await CampoRecusadoAsync(host, "/api/v1/produtos?tamanhoPagina=0"),
            await CampoRecusadoAsync(host, "/api/v1/produtos?tamanhoPagina=101"),
            await CampoRecusadoAsync(host, "/api/v1/produtos?pagina=102&tamanhoPagina=20"),
            await CampoRecusadoAsync(host, $"/api/v1/produtos?nome={new string('p', 81)}"),
        };

        salesforce.Consultas().ShouldHaveSingleItem().ShouldEndWith(" ORDER BY Name, Id LIMIT 21 OFFSET 0");
        padrao.GetProperty("pagina").GetInt32().ShouldBe(1);
        padrao.GetProperty("tamanhoPagina").GetInt32().ShouldBe(20);
        campos.ShouldBe(["pagina", "tamanhoPagina", "tamanhoPagina", "pagina", "nome"]);
    }

    [Fact]
    public async Task DeveResponderOProduto_QuandoExistirAtivoOuInativo()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta($" FROM Product2 WHERE Id = '{IdProduto}'", 200, Registros(ProdutoAtivo));
        salesforce.ResponderConsulta($" FROM Product2 WHERE Id = '{IdInativo}'", 200, Registros(ProdutoInativo));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var ativo = await ChamarAsync(host, $"/api/v1/produtos/{IdProduto}", 200);
        var inativo = await ChamarAsync(host, $"/api/v1/produtos/{IdInativo}", 200);

        Resumo(await ativo.ReadAsJsonAsync<JsonElement>()).ShouldBe("01tgL00000WUBbVQAX|Produto Teste 01|PT-01|Licenças|True");
        Resumo(await inativo.ReadAsJsonAsync<JsonElement>()).ShouldBe("01tgL00000WUBbYQAX|Produto Teste 04|PT-04|Serviços|False");
        salesforce.ChamadasApi().Count.ShouldBe(2);
    }

    // O Salesforce devolve zero registros para um id que não existe e para o id de outro objeto.
    [Fact]
    public async Task DeveResponder404ComOCodigo_QuandoOProdutoNaoExistirOuForDeOutroObjeto()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta(" FROM Product2", 200, Registros());
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var naoExiste = await ChamarAsync(host, "/api/v1/produtos/01tgL00000ZZZZZZZZ", 404);
        var deConta = await ChamarAsync(host, $"/api/v1/produtos/{IdDeConta}", 404);

        foreach (var resultado in new[] { naoExiste, deConta })
            await ConferirProdutoNaoEncontradoAsync(resultado);
    }

    [Fact]
    public async Task DeveResponderAListaDePrecosSemPaginacao_QuandoOProdutoTiverPrecos()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta("FROM PricebookEntries", 200, Registros(ProdutoComPrecos));
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var resultado = await ChamarAsync(host, $"/api/v1/produtos/{IdProduto}/precos", 200);

        var precos = await resultado.ReadAsJsonAsync<JsonElement>();
        precos.ValueKind.ShouldBe(JsonValueKind.Array);
        precos.EnumerateArray().Select(preco => preco.EnumerateObject().Select(campo => campo.Name).ToList())
            .ShouldAllBe(campos => campos.SequenceEqual(new[] { "idCrm", "catalogo", "precoUnitario", "ativo" }));
        precos.EnumerateArray().Select(preco =>
                $"{preco.GetProperty("idCrm").GetString()}|{preco.GetProperty("catalogo").GetString()}|" +
                $"{preco.GetProperty("precoUnitario").ValueKind}:{preco.GetProperty("precoUnitario").GetDecimal().ToString(CultureInfo.InvariantCulture)}|{preco.GetProperty("ativo").GetBoolean()}")
            .ShouldBe(["01ugL000006ilavQAA|Catálogo Teste|Number:90.0|True", "01ugL000006ilaxQAA|Standard|Number:105.0|True"]);
        salesforce.ChamadasApi().ShouldHaveSingleItem();
        salesforce.Consultas().ShouldHaveSingleItem().ShouldEndWith($" FROM Product2 WHERE Id = '{IdProduto}'");
    }

    [Fact]
    public async Task DeveResponder404ComOCodigo_QuandoPedirPrecosDeProdutoQueNaoExiste()
    {
        using var salesforce = new SalesforceFalso();
        salesforce.ResponderConsulta("FROM PricebookEntries", 200, Registros());
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var naoExiste = await ChamarAsync(host, "/api/v1/produtos/01tgL00000ZZZZZZZZ/precos", 404);
        var deConta = await ChamarAsync(host, $"/api/v1/produtos/{IdDeConta}/precos", 404);

        foreach (var resultado in new[] { naoExiste, deConta })
            await ConferirProdutoNaoEncontradoAsync(resultado);
    }

    [Fact]
    public async Task DeveResponder400SemChamarOSalesforce_QuandoOIdCrmDoProdutoForInvalido()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var mensagens = new List<string[]>();
        foreach (var idCrm in new[] { "01tgL00000WUBbV", "01tgL00000WUBbVQA", "01tgL00000WUBbVQAXX", "01tgL00000WUBbVQA-" })
        {
            foreach (var url in new[] { $"/api/v1/produtos/{idCrm}", $"/api/v1/produtos/{idCrm}/precos" })
            {
                var resultado = await ChamarAsync(host, url, 400);
                mensagens.Add(Mensagens(await resultado.ReadAsJsonAsync<JsonElement>(), "idCrm"));
            }
        }

        mensagens.Count.ShouldBe(8);
        mensagens.ShouldAllBe(mensagem => mensagem.Length == 1 && mensagem[0] == MensagemIdCrm);
        salesforce.Chamadas().ShouldBeEmpty();
    }

    private static async Task ConferirProdutoNaoEncontradoAsync(IScenarioResult resultado)
    {
        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("produtos.produto_nao_encontrado");
        problema.GetProperty("detail").GetString().ShouldBe("Produto não encontrado no Salesforce.");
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

    private static string Resumo(JsonElement produto) =>
        $"{produto.GetProperty("idCrm").GetString()}|{produto.GetProperty("nome").GetString()}|{produto.GetProperty("codigo").GetString()}|" +
        $"{produto.GetProperty("familia").GetString()}|{produto.GetProperty("ativo").GetBoolean()}";
}
