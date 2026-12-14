namespace IntegrationHub.IntegrationTests.Api.Salesforce;

// As consultas ao Salesforce que a Api expõe e as respostas no formato gravado da org de dev, com valores inventados. A rota
// nova de consulta entra em Todas, e as classes de Api/Salesforce passam a testá-la.
public static class ConsultasSalesforceTeste
{
    public const string AutorId = "6f1d2c3b-4a59-4e8d-9c7b-1a2b3c4d5e6f";
    public const string AutorNome = "Analista Teste";
    public const string IdLead = "00QgL00000m8lSjUAI";
    public const string IdCaso = "500gL00001naJnSQAU";
    public const string IdProduto = "01tgL00000WUBbVQAX";

    // O trace da requisição, mandado no traceparent, para conferir o traceId gravado.
    public const string TraceId = "4bf92f3577b34da6a3ce929d0e0e4736";
    public const string Traceparent = $"00-{TraceId}-00f067aa0ba902b7-01";

    public static readonly object LeadLara = Lead(IdLead, "Lara Teste", "Empresa Teste A", "lara.teste@example.com", "+55 11 5555-0300",
        "Open - Not Contacted", "Web", "2026-12-09T16:21:33.000+0000");

    public static readonly object LeadNina = Lead("00QgL00000m8lSlUAI", "Nina Ficticia", "Empresa Teste C", "nina.ficticia@example.com",
        "+55 11 5555-0320", "Open - Not Contacted", "Partner Referral", "2026-12-09T16:21:33.000+0000");

    public static readonly object CasoTreinamento = Caso(IdCaso, "00001031", "Caso Teste 06 - Pedido de treinamento", "Escalated", "Low",
        "Phone", "001gL00002ICAD9QAP", "2026-12-14T17:43:58.000+0000", null);

    public static readonly object ProdutoAtivo = Produto(IdProduto, "Produto Teste 01", "PT-01", "Licenças", ativo: true);

    // O produto na consulta de preços: só o Id e a subconsulta, com um preço em cada catálogo ativo.
    public static readonly object ProdutoComPrecos = new
    {
        attributes = new { type = "Product2", url = $"/services/data/v68.0/sobjects/Product2/{IdProduto}" },
        Id = IdProduto,
        PricebookEntries = Registros(
            Preco("01ugL000006ilavQAA", "Catálogo Teste", 90.0m),
            Preco("01ugL000006ilaxQAA", "Standard", 105.0m))
    };

    // A url que responde 200, uma url que a validação recusa (400), o objeto gravado na auditoria e o idCrm do alvo (nulo nas
    // listas).
    public static readonly Consulta[] Todas =
    [
        new("/api/v1/leads", "/api/v1/leads?pagina=0", "Lead", null),
        new($"/api/v1/leads/{IdLead}", "/api/v1/leads/00QgL00000m8lSj", "Lead", IdLead),
        new("/api/v1/casos", "/api/v1/casos?tamanhoPagina=101", "Caso", null),
        new($"/api/v1/casos/{IdCaso}", "/api/v1/casos/500gL00001naJnS", "Caso", IdCaso),
        new("/api/v1/produtos", "/api/v1/produtos?pagina=0", "Produto", null),
        new($"/api/v1/produtos/{IdProduto}", "/api/v1/produtos/01tgL00000WUBbV", "Produto", IdProduto),
        new($"/api/v1/produtos/{IdProduto}/precos", "/api/v1/produtos/01tgL00000WUBbV/precos", "PrecoProduto", IdProduto),
    ];

    public static string TokenAnalista(string sub = AutorId) => TokenTeste.Gerar(sub, ["hub.analista"], nomeCompleto: AutorNome);

    // Cada consulta responde 200 com um registro do objeto dela.
    public static void ResponderComRegistros(SalesforceFalso salesforce)
    {
        salesforce.ResponderConsulta(" FROM Lead", 200, Registros(LeadLara));
        salesforce.ResponderConsulta(" FROM Case", 200, Registros(CasoTreinamento));
        salesforce.ResponderConsulta(" FROM Product2", 200, Registros(ProdutoAtivo));
        // A consulta de preços também é FROM Product2: a subconsulta a separa, com prioridade.
        salesforce.ResponderConsulta("FROM PricebookEntries", 200, Registros(ProdutoComPrecos), prioridade: 1);
    }

    // Cada consulta responde com o mesmo status e corpo, por exemplo um erro do Salesforce.
    public static void ResponderATodas(SalesforceFalso salesforce, int status, object corpo) =>
        salesforce.ResponderConsulta(".", status, corpo);

    public static object Registros(params object[] registros) => new { totalSize = registros.Length, done = true, records = registros };

    // O erro da REST API: uma lista de código e mensagem.
    public static object[] Erro(string codigo, string mensagem) => [new { message = mensagem, errorCode = codigo }];

    public static object Lead(string id, string? nome, string? empresa, string? email, string? telefone, string? status, string? origem,
        string criadoEm) => new
    {
        attributes = new { type = "Lead", url = $"/services/data/v68.0/sobjects/Lead/{id}" },
        Id = id,
        Name = nome,
        Company = empresa,
        Email = email,
        Phone = telefone,
        Status = status,
        LeadSource = origem,
        CreatedDate = criadoEm
    };

    public static object Caso(string id, string? numero, string? assunto, string? status, string? prioridade, string? origem,
        string? contaIdCrm, string criadoEm, string? fechadoEm) => new
    {
        attributes = new { type = "Case", url = $"/services/data/v68.0/sobjects/Case/{id}" },
        Id = id,
        CaseNumber = numero,
        Subject = assunto,
        Status = status,
        Priority = prioridade,
        Origin = origem,
        AccountId = contaIdCrm,
        CreatedDate = criadoEm,
        ClosedDate = fechadoEm
    };

    public static object Produto(string id, string? nome, string? codigo, string? familia, bool ativo) => new
    {
        attributes = new { type = "Product2", url = $"/services/data/v68.0/sobjects/Product2/{id}" },
        Id = id,
        Name = nome,
        ProductCode = codigo,
        Family = familia,
        IsActive = ativo
    };

    public static object Preco(string id, string? catalogo, decimal precoUnitario) => new
    {
        attributes = new { type = "PricebookEntry", url = $"/services/data/v68.0/sobjects/PricebookEntry/{id}" },
        Id = id,
        Pricebook2 = new { attributes = new { type = "Pricebook2", url = "/services/data/v68.0/sobjects/Pricebook2/01sgL00000ALLV7QAP" }, Name = catalogo },
        UnitPrice = precoUnitario,
        IsActive = true
    };

    public sealed record Consulta(string Url, string UrlInvalida, string Objeto, string? AlvoId);
}
