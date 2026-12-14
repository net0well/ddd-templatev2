namespace IntegrationHub.ArchitectureTests;

// Os papéis crm.* saíram do projeto: só hub.analista e hub.admin existem.
public sealed class PapeisTests
{
    private static readonly string[] PastasIgnoradas = ["bin", "obj", "node_modules", ".angular", "dist", ".vs"];

    private static readonly string[] ExtensoesDeTexto =
        [".cs", ".csproj", ".json", ".ts", ".html", ".scss", ".css", ".js", ".mjs", ".props", ".slnx", ".md", ".yml", ".yaml"];

    // Os nomes são montados aqui para este arquivo não citar os papéis por inteiro.
    private static readonly string[] Papeis =
        ["leitura", "atualizacao", "sincronizacao", "exportacao"];

    [Fact]
    public void DeveNaoCitarOsPapeisCrm_QuandoLerOCodigoEOsTestes()
    {
        var nomes = Papeis.Select(papel => string.Concat("crm", ".", papel)).ToList();

        var citacoes = new[] { Solucao.PastaSrc, Solucao.PastaTests }
            .SelectMany(ArquivosDeTexto)
            .Where(arquivo => nomes.Any(nome => File.ReadAllText(arquivo.FullName).Contains(nome, StringComparison.Ordinal)))
            .Select(Solucao.CaminhoRelativo)
            .ToList();

        citacoes.ShouldBeEmpty();
    }

    private static IEnumerable<FileInfo> ArquivosDeTexto(DirectoryInfo pasta)
    {
        foreach (var arquivo in pasta.GetFiles().Where(arquivo => ExtensoesDeTexto.Contains(arquivo.Extension)))
            yield return arquivo;

        foreach (var subpasta in pasta.GetDirectories().Where(subpasta => !PastasIgnoradas.Contains(subpasta.Name)))
        foreach (var arquivo in ArquivosDeTexto(subpasta))
            yield return arquivo;
    }
}
