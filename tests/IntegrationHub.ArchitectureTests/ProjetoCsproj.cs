using System.Xml.Linq;

namespace IntegrationHub.ArchitectureTests;

public sealed record ProjetoCsproj(
    string Nome,
    string Sdk,
    IReadOnlyList<string> Projetos,
    IReadOnlyList<string> Pacotes,
    IReadOnlyList<string> Frameworks)
{
    public static ProjetoCsproj Ler(FileInfo arquivo)
    {
        var xml = XDocument.Load(arquivo.FullName);

        return new ProjetoCsproj(
            Path.GetFileNameWithoutExtension(arquivo.Name),
            xml.Root?.Attribute("Sdk")?.Value ?? string.Empty,
            Itens(xml, "ProjectReference").Select(NomeDoProjeto).ToList(),
            Itens(xml, "PackageReference").ToList(),
            Itens(xml, "FrameworkReference").ToList());
    }

    private static IEnumerable<string> Itens(XDocument xml, string tipo) =>
        xml.Descendants(tipo).Select(item => item.Attribute("Include")?.Value ?? string.Empty);

    // O Include usa barra invertida; troca para barra antes de pegar o nome, para funcionar também no Linux.
    private static string NomeDoProjeto(string caminho) => Path.GetFileNameWithoutExtension(caminho.Replace('\\', '/'));
}
