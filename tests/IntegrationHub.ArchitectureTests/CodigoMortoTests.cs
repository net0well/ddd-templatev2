using System.Xml.Linq;

namespace IntegrationHub.ArchitectureTests;

public sealed class CodigoMortoTests
{
    private static readonly XName EnforceCodeStyleInBuild = "EnforceCodeStyleInBuild";

    // Membro privado sem uso (IDE0051) ou só atribuído e nunca lido (IDE0052) tem de quebrar o build. As regras de estilo
    // só rodam no dotnet build com o EnforceCodeStyleInBuild ligado no Directory.Build.props, sem projeto que o redefina.
    [Fact]
    public void DeveBarrarMembrosPrivadosSemUso_QuandoLerOEditorconfig()
    {
        var linhas = File.ReadAllLines(Path.Combine(Solucao.Raiz.FullName, ".editorconfig"))
            .Select(linha => linha.Trim())
            .ToList();
        var propriedades = XDocument.Load(Path.Combine(Solucao.Raiz.FullName, "Directory.Build.props"));
        var projetosQueRedefinem = new[] { Solucao.PastaSrc, Solucao.PastaTests }
            .SelectMany(pasta => pasta.GetFiles("*.csproj", SearchOption.AllDirectories))
            .Where(arquivo => !Solucao.EstaEmPastaDeBuild(arquivo))
            .Where(arquivo => XDocument.Load(arquivo.FullName).Descendants(EnforceCodeStyleInBuild).Any())
            .Select(Solucao.CaminhoRelativo)
            .ToList();

        var secaoCs = linhas.SkipWhile(linha => linha != "[*.cs]").Skip(1).TakeWhile(linha => !linha.StartsWith('[')).ToList();

        secaoCs.ShouldContain("dotnet_diagnostic.IDE0051.severity = error");
        secaoCs.ShouldContain("dotnet_diagnostic.IDE0052.severity = error");
        propriedades.Descendants(EnforceCodeStyleInBuild).Select(propriedade => propriedade.Value.Trim()).ShouldBe(["true"]);
        projetosQueRedefinem.ShouldBeEmpty();
    }
}
