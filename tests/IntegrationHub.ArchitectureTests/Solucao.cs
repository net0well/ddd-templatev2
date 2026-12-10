using System.Reflection;

namespace IntegrationHub.ArchitectureTests;

public static class Solucao
{
    public static DirectoryInfo Raiz { get; } = EncontrarRaiz();

    public static DirectoryInfo PastaSrc => new(Path.Combine(Raiz.FullName, "src"));

    public static DirectoryInfo PastaTests => new(Path.Combine(Raiz.FullName, "tests"));

    public static IReadOnlyList<ProjetoCsproj> ProjetosDeSrc() =>
        PastaSrc.GetFiles("*.csproj", SearchOption.AllDirectories)
            .Where(arquivo => !EstaEmPastaDeBuild(arquivo))
            .Select(ProjetoCsproj.Ler)
            .ToList();

    // O AppHost fica de fora: ele não tem código da aplicação e o projeto de testes não o referencia.
    public static IReadOnlyList<Assembly> AssembliesDeSrc() =>
        ProjetosDeSrc()
            .Where(projeto => projeto.Nome != "IntegrationHub.AppHost")
            .Select(projeto => Assembly.Load(projeto.Nome))
            .ToList();

    public static IReadOnlyList<FileInfo> ArquivosCsDeSrc() =>
        PastaSrc.GetFiles("*.cs", SearchOption.AllDirectories)
            .Where(arquivo => !EstaEmPastaDeBuild(arquivo))
            .ToList();

    // Código C# de src/ e tests/.
    public static IReadOnlyList<FileInfo> ArquivosCs() =>
        new[] { PastaSrc, PastaTests }
            .SelectMany(pasta => pasta.GetFiles("*.cs", SearchOption.AllDirectories))
            .Where(arquivo => !EstaEmPastaDeBuild(arquivo))
            .ToList();

    public static string CaminhoRelativo(FileInfo arquivo) => Path.GetRelativePath(Raiz.FullName, arquivo.FullName);

    public static bool EstaEmPastaDeBuild(FileSystemInfo item) =>
        item.FullName.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(parte => parte is "bin" or "obj");

    private static DirectoryInfo EncontrarRaiz()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (pasta is not null && !File.Exists(Path.Combine(pasta.FullName, "IntegrationHub.slnx")))
            pasta = pasta.Parent;

        return pasta ?? throw new InvalidOperationException("IntegrationHub.slnx não encontrado acima da pasta dos testes.");
    }
}
