using System.Text.RegularExpressions;

namespace IntegrationHub.ArchitectureTests;

// Estrutura e regras do app Angular, lidas dos arquivos de src/app.
public sealed partial class FrontEndTests
{
    private static readonly string[] ArquivosPermitidosNaRaiz =
        ["app.ts", "app.html", "app.scss", "app.spec.ts", "app.config.ts", "app.routes.ts"];

    private static readonly string[] PastasDaRaiz = ["core", "shared", "features"];

    private static readonly string[] AreasAtuais = ["status", "avisos"];

    private static DirectoryInfo PastaApp =>
        new(Path.Combine(Solucao.PastaSrc.FullName, "IntegrationHub.Web.Client", "src", "app"));

    [Fact]
    public void DeveOrganizarEmCoreSharedEFeatures_QuandoForOAppAngular()
    {
        var arquivosSoltos = PastaApp.GetFiles()
            .Select(arquivo => arquivo.Name)
            .Where(nome => !ArquivosPermitidosNaRaiz.Contains(nome))
            .ToList();
        var pastas = PastaApp.GetDirectories().Select(pasta => pasta.Name).ToList();
        var pastaFeatures = new DirectoryInfo(Path.Combine(PastaApp.FullName, "features"));
        var areas = pastaFeatures.GetDirectories().Select(pasta => pasta.Name).ToList();
        var rotasDoApp = File.ReadAllText(Path.Combine(PastaApp.FullName, "app.routes.ts"));
        var areasSemRotasLazy = areas
            .Where(area => !File.Exists(Path.Combine(pastaFeatures.FullName, area, $"{area}.routes.ts"))
                || !Regex.IsMatch(rotasDoApp,
                    $@"loadChildren:\s*\(\)\s*=>\s*import\(\s*['""]\./features/{Regex.Escape(area)}/{Regex.Escape(area)}\.routes['""]\s*\)"))
            .ToList();

        arquivosSoltos.ShouldBeEmpty();
        pastas.ShouldBe(PastasDaRaiz, ignoreOrder: true);
        pastaFeatures.GetFiles().ShouldBeEmpty();
        AreasAtuais.ShouldBeSubsetOf(areas);
        areasSemRotasLazy.ShouldBeEmpty();
    }

    [Fact]
    public void DeveNaoUsarHttpClientEmComponentes_QuandoForOAppAngular()
    {
        var violacoes = ArquivosTs()
            .Where(arquivo => arquivo.Name.EndsWith(".component.ts", StringComparison.Ordinal))
            .Where(arquivo => UsaHttp().IsMatch(File.ReadAllText(arquivo.FullName)))
            .Select(Solucao.CaminhoRelativo)
            .ToList();

        violacoes.ShouldBeEmpty();
    }

    [Fact]
    public void DeveManterAsRegrasSemAngular_QuandoForUmArquivoDeRegras()
    {
        var violacoes = ArquivosTs()
            .Where(arquivo => !EhTeste(arquivo) && EhArquivoPuro(arquivo))
            .Where(arquivo => ImportaAngular().IsMatch(File.ReadAllText(arquivo.FullName)))
            .Select(Solucao.CaminhoRelativo)
            .ToList();

        violacoes.ShouldBeEmpty();
    }

    // O OnPush é o padrão do Angular 22: basta não haver outra estratégia.
    [Fact]
    public void DeveUsarOnPushSemNgModuleNemAny_QuandoForOAppAngular()
    {
        var violacoes = ArquivosTs()
            .SelectMany(arquivo =>
            {
                var codigo = SemComentariosNemTextos(File.ReadAllText(arquivo.FullName));
                var caminho = Solucao.CaminhoRelativo(arquivo);
                var achados = new List<string>();
                if (EstrategiaNaoOnPush().IsMatch(codigo))
                    achados.Add($"{caminho}: ChangeDetectionStrategy diferente de OnPush");
                if (NgModule().IsMatch(codigo))
                    achados.Add($"{caminho}: @NgModule");
                if (!EhTeste(arquivo) && TipoAny().IsMatch(codigo))
                    achados.Add($"{caminho}: any");
                return achados;
            })
            .ToList();

        violacoes.ShouldBeEmpty();
    }

    [Fact]
    public void DeveSeguirAsRegrasDeNomes_QuandoForOAppAngular()
    {
        var pastasForaDoPadrao = PastaApp.GetDirectories("*", SearchOption.AllDirectories)
            .Where(pasta => !PastaKebabCase().IsMatch(pasta.Name))
            .Select(pasta => Path.GetRelativePath(Solucao.Raiz.FullName, pasta.FullName))
            .ToList();
        var arquivosForaDoPadrao = PastaApp.GetFiles("*", SearchOption.AllDirectories)
            .Where(arquivo => arquivo.Name != ".gitkeep" && !ArquivoKebabCase().IsMatch(arquivo.Name))
            .Select(Solucao.CaminhoRelativo)
            .ToList();
        var classesSemSufixo = ArquivosTs()
            .SelectMany(arquivo => ClassesSemSufixo(arquivo).Select(classe => $"{Solucao.CaminhoRelativo(arquivo)}: {classe}"))
            .ToList();

        pastasForaDoPadrao.ShouldBeEmpty();
        arquivosForaDoPadrao.ShouldBeEmpty();
        classesSemSufixo.ShouldBeEmpty();
    }

    [Fact]
    public void DeveTerTesteParaCadaRegraEServico_QuandoForOAppAngular()
    {
        var semTeste = ArquivosTs()
            .Where(arquivo => !EhTeste(arquivo))
            .Where(arquivo => EhArquivoPuro(arquivo)
                || arquivo.Name.EndsWith(".service.ts", StringComparison.Ordinal)
                || arquivo.Name.EndsWith(".guard.ts", StringComparison.Ordinal)
                || arquivo.Name.EndsWith(".interceptor.ts", StringComparison.Ordinal))
            .Where(arquivo => !File.Exists(Path.ChangeExtension(arquivo.FullName, ".spec.ts")))
            .Select(Solucao.CaminhoRelativo)
            .ToList();

        semTeste.ShouldBeEmpty();
    }

    private static IEnumerable<FileInfo> ArquivosTs() => PastaApp.GetFiles("*.ts", SearchOption.AllDirectories);

    private static bool EhTeste(FileInfo arquivo) => arquivo.Name.EndsWith(".spec.ts", StringComparison.Ordinal);

    // Regra de tela em TypeScript puro: arquivos de pastas "regras" e de shared/formatos.
    private static bool EhArquivoPuro(FileInfo arquivo)
    {
        var partes = Path.GetRelativePath(PastaApp.FullName, arquivo.DirectoryName!)
            .Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return partes.Contains("regras") || partes is ["shared", "formatos", ..];
    }

    private static IEnumerable<string> ClassesSemSufixo(FileInfo arquivo)
    {
        var sufixo = arquivo.Name switch
        {
            _ when arquivo.Name.EndsWith(".component.ts", StringComparison.Ordinal) => "Component",
            _ when arquivo.Name.EndsWith(".service.ts", StringComparison.Ordinal) => "Service",
            _ => null
        };
        if (sufixo is null)
            return [];

        return ClasseDeclarada().Matches(SemComentariosNemTextos(File.ReadAllText(arquivo.FullName)))
            .Select(classe => classe.Groups["nome"].Value)
            .Where(nome => !nome.EndsWith(sufixo, StringComparison.Ordinal));
    }

    private static string SemComentariosNemTextos(string codigo) => ComentarioOuTexto().Replace(codigo, " ");

    [GeneratedRegex(@"""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'|`(?:\\.|[^`\\])*`|//[^\n]*|/\*[\s\S]*?\*/")]
    private static partial Regex ComentarioOuTexto();

    [GeneratedRegex(@"\bHttpClient\b|['""]@angular/common/http['""]")]
    private static partial Regex UsaHttp();

    [GeneratedRegex(@"['""]@angular/")]
    private static partial Regex ImportaAngular();

    [GeneratedRegex(@"ChangeDetectionStrategy\s*\.\s*(Eager|Default)\b")]
    private static partial Regex EstrategiaNaoOnPush();

    [GeneratedRegex(@"@NgModule\b")]
    private static partial Regex NgModule();

    [GeneratedRegex(@"\bany\b")]
    private static partial Regex TipoAny();

    [GeneratedRegex(@"\bclass\s+(?<nome>[A-Za-z_$][\w$]*)")]
    private static partial Regex ClasseDeclarada();

    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex PastaKebabCase();

    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*(\.(component|service|guard|interceptor|routes|config))?(\.spec\.ts|\.ts|\.html|\.scss)$")]
    private static partial Regex ArquivoKebabCase();
}
