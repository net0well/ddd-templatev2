using System.Globalization;
using System.Text;
using System.Text.Json;
using Alba;
using IntegrationHub.IntegrationTests.Api.Salesforce;
using static IntegrationHub.IntegrationTests.Api.Salesforce.AtualizacoesSalesforceTeste;

namespace IntegrationHub.IntegrationTests.Api.AtualizacaoImediata;

// O que a validação recusa responde 400 comum.validacao, com a mensagem no campo, sem chamar o Salesforce. Cada pedido sai
// com um usuário diferente: o 400 gasta a vez da política de limite do Salesforce.
public sealed class ValidacaoAtualizacaoTests(Infraestrutura infraestrutura)
{
    private const string MensagemSemCampo = "Informe pelo menos um campo para atualizar.";
    private const string MensagemIdCrm = "Informe um ID do Salesforce com 18 caracteres.";
    private const string MensagemEmail = "Informe um e-mail válido.";

    // Cada campo de texto de cada rota: o nome no corpo, o nome na mensagem e o tamanho do campo no Salesforce.
    private static readonly CampoTexto[] CamposTexto =
    [
        new($"/api/v1/contas/{IdConta}", "nome", "Nome", 255),
        new($"/api/v1/contas/{IdConta}", "telefone", "Telefone", 40),
        new($"/api/v1/contas/{IdConta}", "site", "Site", 255),
        new($"/api/v1/contas/{IdConta}", "setor", "Setor", 255),
        new($"/api/v1/contatos/{IdContato}", "email", "Email", 80),
        new($"/api/v1/contatos/{IdContato}", "telefone", "Telefone", 40),
        new($"/api/v1/contatos/{IdContato}", "cargo", "Cargo", 128),
        new($"/api/v1/oportunidades/{IdOportunidade}", "etapa", "Etapa", 255),
    ];

    private int _usuarios;

    [Fact]
    public async Task DeveResponder400SemChamarOSalesforce_QuandoOCorpoNaoTiverCampo()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var erros = new List<string>();
        foreach (var atualizacao in Todas)
            erros.Add($"{atualizacao.Url}: {await ErrosAsync(host, atualizacao.Url, "{}")}");

        // A regra é do corpo inteiro: a mensagem sai na chave vazia.
        erros.ShouldBe(Todas.Select(atualizacao => $"{atualizacao.Url}: ={MensagemSemCampo}"));
        salesforce.Chamadas().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder400SemChamarOSalesforce_QuandoOCorpoTiverSoCamposDesconhecidosOuNulos()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var erros = new List<string>();
        foreach (var atualizacao in Todas)
        {
            var nulos = JsonSerializer.Serialize(atualizacao.CamposAceitos.ToDictionary(campo => campo, _ => (string?)null));
            erros.Add($"{atualizacao.Url}: {await ErrosAsync(host, atualizacao.Url, """{"desconhecido":"valor","Id":"x"}""")}");
            erros.Add($"{atualizacao.Url}: {await ErrosAsync(host, atualizacao.Url, nulos)}");
        }

        erros.ShouldBe(Todas.SelectMany(atualizacao => new[]
        {
            $"{atualizacao.Url}: ={MensagemSemCampo}",
            $"{atualizacao.Url}: ={MensagemSemCampo}",
        }));
        salesforce.Chamadas().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder400NoCampoSemChamarOSalesforce_QuandoUmTextoVierVazioOuSoComEspacos()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var erros = new List<string>();
        foreach (var campo in CamposTexto)
        {
            foreach (var valor in new[] { "", "   " })
                erros.Add($"{campo.Url} {campo.Nome}: {await ErrosAsync(host, campo.Url, Corpo(campo.Nome, valor))}");
        }

        erros.ShouldBe(CamposTexto.SelectMany(campo => Enumerable.Repeat(
            $"{campo.Url} {campo.Nome}: {campo.Nome}='{campo.Rotulo}' não pode ficar vazio.", 2)));
        salesforce.Chamadas().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder400NoCampoSemChamarOSalesforce_QuandoUmTextoForNA()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var erros = new List<string>();
        foreach (var campo in CamposTexto)
        {
            foreach (var valor in new[] { "#N/A", "#n/a", " #N/A " })
                erros.Add($"{campo.Url} {campo.Nome}: {await ErrosAsync(host, campo.Url, Corpo(campo.Nome, valor))}");
        }

        erros.ShouldBe(CamposTexto.SelectMany(campo => Enumerable.Repeat(
            $"{campo.Url} {campo.Nome}: {campo.Nome}='{campo.Rotulo}' não aceita o valor #N/A.", 3)));
        salesforce.Chamadas().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder400NoCampoSemChamarOSalesforce_QuandoUmTextoPassarDoTamanhoDoCampo()
    {
        using var salesforce = new SalesforceFalso();
        AtualizacoesSalesforceTeste.ResponderAtualizado(salesforce);
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var campos = new List<string>();
        foreach (var campo in CamposTexto)
        {
            var problema = await ProblemaAsync(host, campo.Url, Corpo(campo.Nome, Texto(campo, campo.Tamanho + 1)));
            var erro = problema.GetProperty("errors").EnumerateObject().ShouldHaveSingleItem();
            var mensagem = erro.Value.EnumerateArray().ShouldHaveSingleItem().GetString();
            campos.Add($"{campo.Url} {erro.Name}: {mensagem!.Contains(campo.Tamanho.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)}");
        }

        campos.ShouldBe(CamposTexto.Select(campo => $"{campo.Url} {campo.Nome}: True"));
        salesforce.Chamadas().ShouldBeEmpty();

        // O tamanho exato do campo passa e vai ao Salesforce.
        var exatos = new List<int>();
        foreach (var campo in CamposTexto)
            exatos.Add(await StatusAsync(host, campo.Url, Corpo(campo.Nome, Texto(campo, campo.Tamanho))));

        exatos.ShouldAllBe(status => status == 204);
        salesforce.ChamadasApi().Count.ShouldBe(CamposTexto.Length);
    }

    [Fact]
    public async Task DeveResponder400NoCampoEmailSemChamarOSalesforce_QuandoOEmailForInvalido()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);
        string[] invalidos = ["nao-e-um-email", "contato@", "@example.com", "contato teste@example.com", "contato@@example.com"];

        var erros = new List<string>();
        foreach (var email in invalidos)
            erros.Add($"{email}: {await ErrosAsync(host, $"/api/v1/contatos/{IdContato}", Corpo("email", email))}");

        erros.ShouldBe(invalidos.Select(email => $"{email}: email={MensagemEmail}"));
        salesforce.Chamadas().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder400NoCampoValorSemChamarOSalesforce_QuandoOValorForNegativoOuTiverMaisDeDuasCasas()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var campos = new List<string>();
        foreach (var valor in new[] { "-1", "-0.01", "10.123" })
        {
            var problema = await ProblemaAsync(host, $"/api/v1/oportunidades/{IdOportunidade}", $$"""{"valor":{{valor}}}""");
            var erro = problema.GetProperty("errors").EnumerateObject().ShouldHaveSingleItem();
            campos.Add($"{valor}: {erro.Name} {erro.Value.EnumerateArray().Count()}");
        }

        campos.ShouldBe(["-1: valor 1", "-0.01: valor 1", "10.123: valor 1"]);
        salesforce.Chamadas().ShouldBeEmpty();
    }

    // A data fora de yyyy-MM-dd, a data que não existe e o valor em texto não passam da leitura do corpo: a mensagem sai no
    // caminho do campo no JSON (e também no parâmetro do corpo, que fica sem valor).
    [Fact]
    public async Task DeveResponder400ComFormatoInvalidoSemChamarOSalesforce_QuandoADataOuOValorNaoPuderemSerLidos()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);
        var corpos = new (string Corpo, string Campo)[]
        {
            ("""{"dataFechamento":"2027-1-5"}""", "dataFechamento"),
            ("""{"dataFechamento":"2027-02-30"}""", "dataFechamento"),
            ("""{"valor":"10"}""", "valor"),
        };

        var erros = new List<string>();
        foreach (var (corpo, campo) in corpos)
        {
            var problema = await ProblemaAsync(host, $"/api/v1/oportunidades/{IdOportunidade}", corpo);
            var mensagens = problema.GetProperty("errors").EnumerateObject()
                .Select(erro => $"{erro.Name}={string.Join(", ", erro.Value.EnumerateArray().Select(mensagem => mensagem.GetString()))}");
            erros.Add($"{campo}: {string.Join("; ", mensagens.Order(StringComparer.Ordinal))}");
        }

        erros.ShouldBe(corpos.Select(corpo =>
            $"{corpo.Campo}: $.{corpo.Campo}=Valor ausente ou em formato inválido.; campos=Valor ausente ou em formato inválido."));
        salesforce.Chamadas().ShouldBeEmpty();
    }

    [Fact]
    public async Task DeveResponder400NoCampoIdCrmSemChamarOSalesforce_QuandoOIdCrmDoPatchForInvalido()
    {
        using var salesforce = new SalesforceFalso();
        await using var host = await AppTeste.IniciarAsync(infraestrutura, salesforce.Configurar);

        var erros = new List<string>();
        foreach (var atualizacao in Todas)
        {
            var corpo = JsonSerializer.Serialize(atualizacao.Corpo);
            var base17 = atualizacao.IdCrm[..17];
            // A forma curta de 15 caracteres, um a menos, um a mais e um sinal no lugar de uma letra.
            foreach (var idCrm in new[] { atualizacao.IdCrm[..15], base17, atualizacao.IdCrm + "X", base17 + "-" })
            {
                var url = atualizacao.Url.Replace(atualizacao.IdCrm, idCrm, StringComparison.Ordinal);
                erros.Add($"{atualizacao.Objeto}: {await ErrosAsync(host, url, corpo)}");
            }
        }

        erros.ShouldBe(Todas.SelectMany(atualizacao => Enumerable.Repeat($"{atualizacao.Objeto}: idCrm={MensagemIdCrm}", 4)));
        salesforce.Chamadas().ShouldBeEmpty();
    }

    private static string Corpo(string campo, string valor) => JsonSerializer.Serialize(new Dictionary<string, string> { [campo] = valor });

    // Um texto com o tamanho pedido; no e-mail, um e-mail válido com esse tamanho.
    private static string Texto(CampoTexto campo, int tamanho) =>
        campo.Nome == "email" ? $"{new string('a', 40)}@{new string('b', tamanho - 45)}.com" : new string('a', tamanho);

    // Os erros do 400 como "campo=mensagem; campo=mensagem".
    private async Task<string> ErrosAsync(IAlbaHost host, string url, string corpo)
    {
        var problema = await ProblemaAsync(host, url, corpo);

        return string.Join("; ", problema.GetProperty("errors").EnumerateObject()
            .SelectMany(erro => erro.Value.EnumerateArray().Select(mensagem => $"{erro.Name}={mensagem.GetString()}")));
    }

    private async Task<JsonElement> ProblemaAsync(IAlbaHost host, string url, string corpo)
    {
        var resultado = await AtualizarAsync(host, url, corpo);
        resultado.Context.Response.StatusCode.ShouldBe(400);
        var problema = await resultado.ReadAsJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().ShouldBe("comum.validacao");

        return problema;
    }

    private async Task<int> StatusAsync(IAlbaHost host, string url, string corpo) =>
        (await AtualizarAsync(host, url, corpo)).Context.Response.StatusCode;

    private Task<IScenarioResult> AtualizarAsync(IAlbaHost host, string url, string corpo)
    {
        var usuario = $"admin-{Interlocked.Increment(ref _usuarios)}";

        return host.Scenario(cenario =>
        {
            cenario.Post.Url(url);
            cenario.ConfigureHttpContext(contexto =>
            {
                contexto.Request.Method = "PATCH";
                contexto.Request.ContentType = "application/json";
                contexto.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(corpo));
            });
            cenario.WithBearerToken(TokenAdmin(usuario));
            cenario.IgnoreStatusCode();
        });
    }

    private sealed record CampoTexto(string Url, string Nome, string Rotulo, int Tamanho);
}
