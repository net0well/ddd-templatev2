using System.Text.Encodings.Web;
using System.Text.Json;

namespace IntegrationHub.IntegrationTests.Api.Salesforce;

// As atualizações imediatas que a Api expõe, com um corpo válido de cada uma, o JSON que o Salesforce recebe e os campos
// gravados na auditoria. Os ids seguem o formato gravado na org de dev. A rota nova de atualização entra em Todas, e as
// classes que percorrem a lista passam a testá-la.
public static class AtualizacoesSalesforceTeste
{
    public const string AutorId = ConsultasSalesforceTeste.AutorId;
    public const string AutorNome = "Admin Teste";
    public const string IdConta = "001gL00002ICAD7QAP";
    public const string IdContato = "003gL00001MkfZGQAZ";
    public const string IdOportunidade = "006gL00000aqXzFQAU";

    public static readonly Atualizacao[] Todas =
    [
        new($"/api/v1/contas/{IdConta}", "/api/v1/contas/001gL00002ICAD7", new { nome = "Conta Teste", telefone = "+55 11 5555-0100" },
            "Conta", IdConta, $"sobjects/Account/{IdConta}", """{"Name":"Conta Teste","Phone":"+55 11 5555-0100"}""", "nome,telefone",
            "contas.conta_nao_encontrada", "Conta não encontrada no Salesforce.", ["nome", "telefone", "site", "setor"]),
        new($"/api/v1/contatos/{IdContato}", "/api/v1/contatos/003gL00001MkfZG",
            new { email = "contato.teste@example.com", cargo = "Gerente de Compras" }, "Contato", IdContato, $"sobjects/Contact/{IdContato}",
            """{"Email":"contato.teste@example.com","Title":"Gerente de Compras"}""", "email,cargo",
            "contatos.contato_nao_encontrado", "Contato não encontrado no Salesforce.", ["email", "telefone", "cargo"]),
        new($"/api/v1/oportunidades/{IdOportunidade}", "/api/v1/oportunidades/006gL00000aqXzF",
            new { etapa = "Prospecting", valor = 10000.5m, dataFechamento = "2027-01-15" }, "Oportunidade", IdOportunidade,
            $"sobjects/Opportunity/{IdOportunidade}", """{"StageName":"Prospecting","Amount":10000.5,"CloseDate":"2027-01-15"}""",
            "etapa,valor,dataFechamento", "oportunidades.oportunidade_nao_encontrada", "Oportunidade não encontrada no Salesforce.",
            ["etapa", "valor", "dataFechamento"]),
    ];

    public static string TokenAdmin(string sub = AutorId) =>
        TokenTeste.Gerar(sub, ["hub.admin", "hub.analista"], nomeCompleto: AutorNome);

    // O JSON que o Salesforce recebeu, sem os escapes do serializador (o + do telefone sai como \u002B), para comparar
    // com o esperado; o número continua número e o texto continua texto.
    public static string CorpoJson(string? corpo) =>
        JsonSerializer.Serialize(JsonDocument.Parse(corpo ?? string.Empty).RootElement,
            new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    // Cada PATCH responde 204, como o Salesforce responde quando aceita a alteração.
    public static void ResponderAtualizado(SalesforceFalso salesforce)
    {
        foreach (var atualizacao in Todas)
            salesforce.Responder("PATCH", atualizacao.Caminho, 204);
    }

    // A url com o idCrm válido e com um que a validação recusa (400), o corpo enviado, o objeto gravado na auditoria, o caminho
    // do PATCH no Salesforce, o JSON que ele recebe, os campos gravados, o 404 da rota e todos os campos que o corpo aceita.
    public sealed record Atualizacao(
        string Url,
        string UrlInvalida,
        object Corpo,
        string Objeto,
        string IdCrm,
        string Caminho,
        string CorpoNoSalesforce,
        string Campos,
        string CodigoNaoEncontrado,
        string MensagemNaoEncontrado,
        string[] CamposAceitos);
}
