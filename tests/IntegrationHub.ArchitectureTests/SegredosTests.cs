using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace IntegrationHub.ArchitectureTests;

// Segredos só por User Secrets no dev e cofre na produção: nenhum appsettings traz valor, e o AppHost os declara secretos.
public sealed class SegredosTests
{
    private static readonly string[] ChavesSecretas = ["ClientSecret", "SenhaTemporaria"];
    private static readonly string[] CredenciaisSalesforce = ["Conectores:Salesforce:ClientId", "Conectores:Salesforce:ClientSecret"];

    [Fact]
    public void DeveNaoTerSegredoNosAppsettingsEUsarParametroSecreto_QuandoLerAConfiguracao()
    {
        var arquivos = Appsettings();

        var preenchidos = arquivos
            .SelectMany(arquivo => SegredosPreenchidos(File.ReadAllText(arquivo.FullName))
                .Select(chave => $"{Solucao.CaminhoRelativo(arquivo)}: {chave}"))
            .ToList();

        arquivos.ShouldNotBeEmpty();
        preenchidos.ShouldBeEmpty();
        SegredosPreenchidos("""{ "Identidade": { "Keycloak": { "ClientSecret": "valor" } }, "Bootstrap": { "SenhaTemporaria": "" } }""")
            .ShouldBe(["Identidade:Keycloak:ClientSecret"]);
        ParametrosSecretosDoAppHost().ShouldContain("keycloak-segredo-client-gestao-usuarios");
    }

    // A credencial do conector vem só de User Secrets, AppHost ou cofre: nem a chave vazia fica num appsettings.
    [Fact]
    public void DeveNaoTerAsCredenciaisDoSalesforce_QuandoLerOsAppsettings()
    {
        var arquivos = Appsettings();

        var encontradas = arquivos
            .SelectMany(arquivo => Caminhos(File.ReadAllText(arquivo.FullName))
                .Where(caminho => CredenciaisSalesforce.Contains(caminho, StringComparer.OrdinalIgnoreCase))
                .Select(caminho => $"{Solucao.CaminhoRelativo(arquivo)}: {caminho}"))
            .ToList();

        arquivos.ShouldNotBeEmpty();
        encontradas.ShouldBeEmpty();
        Caminhos("""{ "Conectores": { "Salesforce": { "VersaoApi": "v68.0", "ClientId": "", "ClientSecret": "valor" } } }""")
            .Where(caminho => CredenciaisSalesforce.Contains(caminho, StringComparer.OrdinalIgnoreCase))
            .ShouldBe(["Conectores:Salesforce:ClientId", "Conectores:Salesforce:ClientSecret"]);
    }

    private static List<FileInfo> Appsettings() =>
        Solucao.PastaSrc.GetFiles("appsettings*.json", SearchOption.AllDirectories)
            .Where(arquivo => !Solucao.EstaEmPastaDeBuild(arquivo) && !arquivo.FullName.Contains("node_modules"))
            .ToList();

    // Caminho de toda chave do JSON, em qualquer nível, preenchida ou não.
    private static List<string> Caminhos(string json)
    {
        using var documento = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        var caminhos = new List<string>();
        Listar(documento.RootElement, "", caminhos);

        return caminhos;
    }

    private static void Listar(JsonElement elemento, string caminho, List<string> caminhos)
    {
        if (elemento.ValueKind != JsonValueKind.Object)
            return;

        foreach (var propriedade in elemento.EnumerateObject())
        {
            var atual = caminho.Length == 0 ? propriedade.Name : $"{caminho}:{propriedade.Name}";
            caminhos.Add(atual);
            Listar(propriedade.Value, atual, caminhos);
        }
    }

    // Caminho de cada chave secreta com texto preenchido, em qualquer nível do JSON.
    private static List<string> SegredosPreenchidos(string json)
    {
        using var documento = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
        var encontrados = new List<string>();
        Procurar(documento.RootElement, "", encontrados);

        return encontrados;
    }

    private static void Procurar(JsonElement elemento, string caminho, List<string> encontrados)
    {
        if (elemento.ValueKind != JsonValueKind.Object)
            return;

        foreach (var propriedade in elemento.EnumerateObject())
        {
            var atual = caminho.Length == 0 ? propriedade.Name : $"{caminho}:{propriedade.Name}";
            var ehSecreta = ChavesSecretas.Contains(propriedade.Name, StringComparer.OrdinalIgnoreCase);

            if (ehSecreta && propriedade.Value.ValueKind == JsonValueKind.String && propriedade.Value.GetString()!.Length > 0)
                encontrados.Add(atual);

            Procurar(propriedade.Value, atual, encontrados);
        }
    }

    // Nomes dos AddParameter(<nome>, secret: true) do Program.cs do AppHost.
    private static List<string> ParametrosSecretosDoAppHost()
    {
        var programa = Path.Combine(Solucao.PastaSrc.FullName, "IntegrationHub.AppHost", "Program.cs");

        return CSharpSyntaxTree.ParseText(File.ReadAllText(programa))
            .GetCompilationUnitRoot()
            .DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Where(chamada => chamada.Expression is MemberAccessExpressionSyntax { Name.Identifier.Text: "AddParameter" })
            .Where(chamada => chamada.ArgumentList.Arguments.Any(argumento =>
                argumento.NameColon?.Name.Identifier.Text == "secret" && argumento.Expression.IsKind(SyntaxKind.TrueLiteralExpression)))
            .Select(chamada => chamada.ArgumentList.Arguments[0].Expression)
            .OfType<LiteralExpressionSyntax>()
            .Select(literal => literal.Token.ValueText)
            .ToList();
    }
}
