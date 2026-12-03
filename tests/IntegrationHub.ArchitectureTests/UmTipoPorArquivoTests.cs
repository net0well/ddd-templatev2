using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace IntegrationHub.ArchitectureTests;

public sealed class UmTipoPorArquivoTests
{
    [Fact]
    public void DeveTerNoMaximoUmTipoComONomeDoArquivo_QuandoForUmArquivoDeSrc()
    {
        var violacoes = Solucao.ArquivosCsDeSrc().SelectMany(Verificar).ToList();

        violacoes.ShouldBeEmpty();
    }

    private static IEnumerable<string> Verificar(FileInfo arquivo)
    {
        var tipos = TiposDePrimeiroNivel(arquivo);
        var esperado = Path.GetFileNameWithoutExtension(arquivo.Name);

        if (tipos.Count > 1)
            yield return $"{Solucao.CaminhoRelativo(arquivo)}: {tipos.Count} tipos ({string.Join(", ", tipos)})";
        else if (tipos.Count == 1 && tipos[0] != esperado)
            yield return $"{Solucao.CaminhoRelativo(arquivo)}: tipo {tipos[0]} em arquivo de outro nome";
    }

    private static List<string> TiposDePrimeiroNivel(FileInfo arquivo) =>
        CSharpSyntaxTree.ParseText(File.ReadAllText(arquivo.FullName))
            .GetCompilationUnitRoot()
            .DescendantNodes()
            .Where(no => no.Parent is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax)
            .Select(no => no switch
            {
                BaseTypeDeclarationSyntax tipo => tipo.Identifier.Text,
                DelegateDeclarationSyntax delegado => delegado.Identifier.Text,
                _ => null
            })
            .OfType<string>()
            .ToList();
}
