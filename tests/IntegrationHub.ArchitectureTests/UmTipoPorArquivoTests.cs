using System.Text.RegularExpressions;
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
        if (EhMigration(arquivo) && NomeMigration.Match(esperado) is { Success: true } migration)
            esperado = migration.Groups["tipo"].Value;

        if (tipos.Count > 1)
            yield return $"{Solucao.CaminhoRelativo(arquivo)}: {tipos.Count} tipos ({string.Join(", ", tipos)})";
        else if (tipos.Count == 1 && tipos[0] != esperado)
            yield return $"{Solucao.CaminhoRelativo(arquivo)}: tipo {tipos[0]} em arquivo de outro nome";
    }

    // O dotnet ef nomeia cada migration como <data e hora>_<Nome>.cs, com o <data e hora>_<Nome>.Designer.cs ao lado.
    private static bool EhMigration(FileInfo arquivo) =>
        arquivo.Directory is { Name: "Migrations", Parent.Name: "IntegrationHub.Persistence" };

    private static readonly Regex NomeMigration = new(@"^\d{14}_(?<tipo>\w+?)(\.Designer)?$");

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
