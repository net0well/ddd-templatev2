namespace IntegrationHub.ArchitectureTests;

public sealed class CodigoMortoTests
{
    // Membro privado sem uso (IDE0051) ou só atribuído e nunca lido (IDE0052) tem de quebrar o build.
    [Fact]
    public void DeveBarrarMembrosPrivadosSemUso_QuandoLerOEditorconfig()
    {
        var linhas = File.ReadAllLines(Path.Combine(Solucao.Raiz.FullName, ".editorconfig"))
            .Select(linha => linha.Trim())
            .ToList();

        var secaoCs = linhas.SkipWhile(linha => linha != "[*.cs]").Skip(1).TakeWhile(linha => !linha.StartsWith('[')).ToList();

        secaoCs.ShouldContain("dotnet_diagnostic.IDE0051.severity = error");
        secaoCs.ShouldContain("dotnet_diagnostic.IDE0052.severity = error");
    }
}
