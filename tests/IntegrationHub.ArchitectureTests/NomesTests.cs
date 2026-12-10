using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace IntegrationHub.ArchitectureTests;

// Nome composto sem "de/da/do": "De", "Da", "Do", "Dos" e "Das" não podem ser uma palavra do nome de um tipo.
public sealed partial class NomesTests
{
    private static readonly string[] Conectores = ["De", "Da", "Do", "Dos", "Das"];

    [Fact]
    public void DeveNaoUsarDeDaDoNosNomesDosTipos_QuandoNomearTipos()
    {
        var arquivos = Solucao.ArquivosCsERazor();

        var violacoes = arquivos
            .SelectMany(arquivo => Tipos(arquivo)
                .Where(TemConector)
                .Select(tipo => $"{Solucao.CaminhoRelativo(arquivo)}: {tipo}"))
            .ToList();

        arquivos.ShouldContain(arquivo => arquivo.Extension == ".razor");
        arquivos.ShouldContain(arquivo => arquivo.FullName.StartsWith(Solucao.PastaTests.FullName, StringComparison.Ordinal));
        violacoes.ShouldBeEmpty();
    }

    [Fact]
    public void DeveAcusarOTipo_QuandoONomeTiverDeDaDoComoPalavra()
    {
        const string codigo = """
            namespace Exemplo;

            public sealed class HistoricoDaConta
            {
                private sealed record LinhaDoLote(string Nome);
            }

            public interface IConsultaDeLeads;
            public enum SituacaoDosItens { Nenhum }
            public delegate void AvisoDasFalhas();
            public sealed class Descricao;
            public sealed record DadosConta;
            public sealed class DominioDocs;
            public interface IDadosService;
            public sealed record ObterPorIdRequest;
            public sealed class RejeitadoPeloCrmException;
            public sealed class AtualizacaoEmLote;
            public sealed record ContaComContatos;
            public sealed record ContatoSemConta;
            """;

        var acusados = TiposDeclarados(codigo).Where(TemConector).ToList();

        acusados.ShouldBe(["HistoricoDaConta", "LinhaDoLote", "IConsultaDeLeads", "SituacaoDosItens", "AvisoDasFalhas"]);
        TemConector("CartaoDoContato").ShouldBeTrue();
        TemConector("IDaApi").ShouldBeTrue();
        TemConector("CartaoContato").ShouldBeFalse();
    }

    // O componente Razor é um tipo com o nome do arquivo.
    private static IEnumerable<string> Tipos(FileInfo arquivo) =>
        arquivo.Extension == ".razor"
            ? [Path.GetFileNameWithoutExtension(arquivo.Name)]
            : TiposDeclarados(File.ReadAllText(arquivo.FullName));

    // Todos os tipos declarados, inclusive os aninhados.
    private static IEnumerable<string> TiposDeclarados(string codigo) =>
        CSharpSyntaxTree.ParseText(codigo)
            .GetCompilationUnitRoot()
            .DescendantNodes()
            .Select(no => no switch
            {
                BaseTypeDeclarationSyntax tipo => tipo.Identifier.Text,
                DelegateDeclarationSyntax delegado => delegado.Identifier.Text,
                _ => null
            })
            .OfType<string>();

    // Palavras do PascalCase: "HistoricoDaConta" tem "Da"; "Descricao", "Dados" e "Docs" não.
    private static bool TemConector(string nome) =>
        PalavraPascalCase().Matches(nome).Any(palavra => Conectores.Contains(palavra.Value));

    [GeneratedRegex("[A-Z][a-z]*")]
    private static partial Regex PalavraPascalCase();
}
